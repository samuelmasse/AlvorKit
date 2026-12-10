namespace AlvorKit;

/// <summary>Owns the Roslyn MSBuildWorkspace, PE/PDB baseline, and chained acknowledged EnC generations for one editable project.</summary>
internal class BridgePatchBaseline : IDisposable
{
    private static readonly Lock MsBuildGate = new();

    private readonly BridgePatchLaunchManifest launch;
    private readonly MSBuildWorkspace workspace;
    private readonly ProjectId projectId;
    private readonly ModuleMetadata moduleMetadata;
    private readonly PEReader peReader;
    private readonly Dictionary<string, string> sources;
    private ChainState chain;

    private BridgePatchBaseline(
        BridgePatchLaunchManifest launch,
        MSBuildWorkspace workspace,
        Project project,
        Compilation compilation,
        ModuleMetadata moduleMetadata,
        PEReader peReader,
        EmitBaseline baseline,
        Dictionary<string, string> sources)
    {
        this.launch = launch;
        this.workspace = workspace;
        projectId = project.Id;
        this.moduleMetadata = moduleMetadata;
        this.peReader = peReader;
        this.sources = sources;
        chain = new() { Solution = project.Solution, Compilation = compilation, Baseline = baseline };
    }

    /// <summary>Gets the immutable editable launch manifest backing this baseline.</summary>
    internal BridgePatchLaunchManifest Launch => launch;

    /// <summary>Gets the number of committed generations in this Roslyn chain.</summary>
    internal int Generation => chain.Generation;

    /// <summary>Opens the MSBuild project matching <paramref name="launch"/> and builds its initial EnC baseline.</summary>
    internal static async Task<BridgePatchBaseline> CreateAsync(
        BridgePatchLaunchManifest launch,
        CancellationToken cancellationToken)
    {
        RegisterMsBuild();
        var diagnostics = new List<string>();
        var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Configuration"] = "Debug",
            ["Optimize"] = "false",
            ["DebugSymbols"] = "true",
            ["DebugType"] = "portable",
            ["PublishTrimmed"] = "false",
            ["PublishReadyToRun"] = "false",
            ["PublishSingleFile"] = "false"
        };

        var workspace = MSBuildWorkspace.Create(properties);
        workspace.LoadMetadataForReferencedProjects = false;
        using var failureReg = workspace.RegisterWorkspaceFailedHandler(args => diagnostics.Add(args.Diagnostic.Message));

        try
        {
            var project = await workspace.OpenProjectAsync(
                Path.GetFullPath(launch.ProjectPath),
                cancellationToken: cancellationToken);

            if (diagnostics.Count > 0)
                throw new InvalidOperationException($"MSBuildWorkspace reported: {string.Join(" | ", diagnostics)}");

            var compilation = await project.GetCompilationAsync(cancellationToken)
                ?? throw new InvalidOperationException("The editable project produced no compilation.");
            RequireNoErrors(compilation, cancellationToken);
            BridgePatchDeltaValidator.VerifyLaunchIdentity(compilation, launch);

            var image = ImmutableArray.Create(File.ReadAllBytes(launch.AssemblyPath));
            var moduleMetadata = ModuleMetadata.CreateFromImage(image);
            var peReader = new PEReader(File.OpenRead(launch.AssemblyPath));
            var baseline = EmitBaseline.CreateInitialBaseline(
                compilation,
                moduleMetadata,
                static _ => default,
                handle => LocalSignature(peReader, handle),
                true);
            var sources = await ReadSourcesAsync(project, cancellationToken);
            return new(launch, workspace, project, compilation, moduleMetadata, peReader, baseline, sources);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    /// <summary>Compiles and validates an edited file against its acknowledged baseline source and emits an EnC delta.</summary>
    internal async Task<BridgePatchDeltaProposal> PrepareAsync(
        string sourcePath,
        string currentSource,
        string updateId,
        CancellationToken cancellationToken)
    {
        sourcePath = Path.GetFullPath(sourcePath);

        if (!sources.TryGetValue(sourcePath, out var previousSource))
            throw new InvalidOperationException($"Source file is not part of editable project '{launch.ProjectPath}': {sourcePath}");

        if (string.Equals(previousSource, currentSource, StringComparison.Ordinal))
            throw new InvalidOperationException($"Source file has no changes relative to generation {chain.Generation}: {sourcePath}");

        var oldDocument = FindDocument(sourcePath);
        var encoding = (await oldDocument.GetTextAsync(cancellationToken)).Encoding ?? new UTF8Encoding(false);
        var nextSolution = chain.Solution.WithDocumentText(
            oldDocument.Id,
            SourceText.From(currentSource, encoding, SourceHashAlgorithm.Sha256));
        var newDocument = nextSolution.GetDocument(oldDocument.Id)
            ?? throw new InvalidOperationException("Updated source document disappeared from the Roslyn solution.");
        var newCompilation = await nextSolution.GetProject(projectId)!.GetCompilationAsync(cancellationToken)
            ?? throw new InvalidOperationException("Updated project produced no compilation.");
        RequireNoErrors(newCompilation, cancellationToken);

        var oldModel = await oldDocument.GetSemanticModelAsync(cancellationToken)
            ?? throw new InvalidOperationException("Original document produced no semantic model.");
        var newModel = await newDocument.GetSemanticModelAsync(cancellationToken)
            ?? throw new InvalidOperationException("Updated document produced no semantic model.");
        var edit = BridgePatchEditValidator.Validate(previousSource, currentSource, oldModel, newModel, cancellationToken);

        return Emit(sourcePath, previousSource, currentSource, nextSolution, newCompilation, edit, updateId, cancellationToken);
    }

    /// <summary>Advances the acknowledged Roslyn generation after the target runtime confirms the delta applied.</summary>
    internal void Commit(BridgePatchDeltaProposal proposal)
    {
        if (proposal.PreviousGeneration != chain.Generation)
            throw new InvalidOperationException("Delta proposal no longer matches the active generation.");

        chain.Solution = proposal.Solution;
        chain.Compilation = proposal.Compilation;
        chain.Baseline = proposal.Baseline;
        sources[proposal.SourcePath] = proposal.ResultSource;
        chain.Generation++;
    }

    /// <summary>Disposes Roslyn workspace, PE metadata, and file streams.</summary>
    public void Dispose()
    {
        peReader.Dispose();
        moduleMetadata.Dispose();
        workspace.Dispose();
    }

    private BridgePatchDeltaProposal Emit(
        string sourcePath,
        string previousSource,
        string currentSource,
        Solution nextSolution,
        Compilation newCompilation,
        BridgePatchValidatedEdit edit,
        string updateId,
        CancellationToken cancellationToken)
    {
        using var metadata = new MemoryStream();
        using var il = new MemoryStream();
        using var pdb = new MemoryStream();
        var semanticEdit = new SemanticEdit(SemanticEditKind.Update, edit.OldSymbol, edit.NewSymbol, null, null, default);
        var result = newCompilation.EmitDifference(
            chain.Baseline, [semanticEdit], static _ => false, metadata, il, pdb, cancellationToken);
        var diagnostics = result.Diagnostics.Select(static d => d.ToString()).ToArray();

        if (!result.Success)
            throw new InvalidOperationException($"Hot Patch emit failed: {string.Join(" | ", diagnostics)}");

        var nextBaseline = result.Baseline ?? throw new InvalidOperationException("Hot Patch emit returned no chained baseline.");
        var metadataBytes = metadata.ToArray();
        var ilBytes = il.ToArray();
        var pdbBytes = pdb.ToArray();
        var tokens = BridgePatchDeltaValidator.Validate(result, metadataBytes);

        var request = new BridgePatchApplyRequest(
            updateId,
            launch.ModuleMvid,
            chain.Generation,
            BridgePatchDeltaValidator.HashText(previousSource),
            BridgePatchDeltaValidator.HashText(currentSource),
            launch.ProjectIdentityHash,
            tokens.MethodToken,
            tokens.ChangedTypeTokens,
            metadataBytes,
            BridgePatchDeltaValidator.HashBytes(metadataBytes),
            ilBytes,
            BridgePatchDeltaValidator.HashBytes(ilBytes),
            pdbBytes,
            BridgePatchDeltaValidator.HashBytes(pdbBytes),
            Path.GetFileName(sourcePath),
            edit.DisplayName);

        return new(chain.Generation, sourcePath, currentSource, nextSolution, newCompilation, nextBaseline, request, diagnostics);
    }

    private Microsoft.CodeAnalysis.Document FindDocument(string sourcePath) =>
        chain.Solution.GetProject(projectId)!.Documents.Single(document =>
            document.FilePath != null
            && string.Equals(Path.GetFullPath(document.FilePath), sourcePath, StringComparison.OrdinalIgnoreCase));

    private static void RegisterMsBuild()
    {
        lock (MsBuildGate)
        {
            if (!MSBuildLocator.IsRegistered)
                MSBuildLocator.RegisterDefaults();
        }
    }

    private static StandaloneSignatureHandle LocalSignature(PEReader reader, MethodDefinitionHandle method)
    {
        var def = reader.GetMetadataReader().GetMethodDefinition(method);
        return def.RelativeVirtualAddress == 0 ? default : reader.GetMethodBody(def.RelativeVirtualAddress).LocalSignature;
    }

    private static async Task<Dictionary<string, string>> ReadSourcesAsync(Project project, CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in project.Documents)
        {
            if (doc.FilePath != null)
                map[Path.GetFullPath(doc.FilePath)] = (await doc.GetTextAsync(cancellationToken)).ToString();
        }

        return map;
    }

    private static void RequireNoErrors(Compilation compilation, CancellationToken cancellationToken)
    {
        var errors = compilation.GetDiagnostics(cancellationToken)
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .ToArray();

        if (errors.Length > 0)
            throw new InvalidOperationException($"Editable project has compiler errors: {string.Join(" | ", errors)}");
    }

    private struct ChainState
    {
        public Solution Solution;
        public Compilation Compilation;
        public EmitBaseline Baseline;
        public int Generation;
    }
}
