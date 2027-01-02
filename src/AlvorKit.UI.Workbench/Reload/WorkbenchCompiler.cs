namespace AlvorKit;

/// <summary>Warm in-memory Roslyn compiler supporting Tier A EnC deltas and Tier B incremental collectible ALC rebuilds.</summary>
public class WorkbenchCompiler : IDisposable
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);
    private static readonly CSharpCompilationOptions BaseCompilationOptions = new(
        OutputKind.DynamicallyLinkedLibrary,
        optimizationLevel: OptimizationLevel.Debug,
        allowUnsafe: true,
        nullableContextOptions: NullableContextOptions.Enable);

    private readonly WorkbenchReloadableProject[] projects;
    private readonly Dictionary<string, int> indexByName = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly MetadataReference[] baseReferences;
    private readonly WorkbenchCompilerProjectState[] states;
    private readonly bool attemptEnc;
    private bool hasBuilt;

    /// <summary>Gets the topologically sorted reloadable projects managed by this compiler.</summary>
    public ReadOnlySpan<WorkbenchReloadableProject> Projects => projects;

    /// <summary>Creates a warm workbench compiler using default base references and EnC enabled when supported.</summary>
    public WorkbenchCompiler(ReadOnlySpan<WorkbenchReloadableProject> projects)
        : this(projects, [], [], true) { }

    /// <summary>Creates a warm workbench compiler using default base references and explicit EnC toggle.</summary>
    public WorkbenchCompiler(ReadOnlySpan<WorkbenchReloadableProject> projects, bool attemptEnc)
        : this(projects, [], [], attemptEnc) { }

    /// <summary>Creates a warm workbench compiler with explicit extra references, generators, and EnC toggle.</summary>
    public WorkbenchCompiler(
        ReadOnlySpan<WorkbenchReloadableProject> projects,
        ReadOnlySpan<string> extraReferencePaths,
        ReadOnlySpan<ISourceGenerator> extraGenerators,
        bool attemptEnc)
    {
        if (projects.IsEmpty)
            throw new ArgumentException("At least one reloadable project is required.", nameof(projects));

        this.projects = [.. projects];
        this.attemptEnc = attemptEnc;
        var sharedGenerators = extraGenerators.ToArray();
        states = new WorkbenchCompilerProjectState[this.projects.Length];

        HashSet<string> excludedNames = [with(StringComparer.OrdinalIgnoreCase)];

        for (var i = 0; i < this.projects.Length; i++)
        {
            var project = this.projects[i];
            excludedNames.Add(project.AssemblyName);
            indexByName[project.AssemblyName] = i;
            states[i] = new(project, WorkbenchReferenceCollector.LoadProjectGenerators(project, sharedGenerators));
        }

        baseReferences = WorkbenchReferenceCollector.CollectBaseReferences(excludedNames, extraReferencePaths);
    }

    /// <summary>Compiles all dirty reloadable projects without attempting Tier A EnC in-place patching.</summary>
    public WorkbenchCompiledBundle Compile(ReadOnlySpan<string> requestedProjectPaths) =>
        CompileOrPatch(requestedProjectPaths, null);

    /// <summary>Returns whether any managed reloadable project has uncompiled source changes on disk.</summary>
    public bool HasDirtySources()
    {
        if (!hasBuilt)
            return true;

        for (var i = 0; i < states.Length; i++)
        {
            if (WorkbenchReferenceCollector.HasDirtySources(states[i]))
                return true;
        }

        return false;
    }

    /// <summary>Attempts Tier A EnC when eligible and supported, otherwise performs warm incremental Tier B compilation.</summary>
    public WorkbenchCompiledBundle CompileOrPatch(
        ReadOnlySpan<string> requestedProjectPaths,
        Func<string, Assembly?>? resolveLoadedAssembly)
    {
        var startTicks = Stopwatch.GetTimestamp();
        var dirty = new bool[projects.Length];
        List<string> changedFiles = [];
        var dirtyProjectCount = 0;
        var singleDirtyIndex = -1;

        for (var i = 0; i < projects.Length; i++)
        {
            var diff = WorkbenchReferenceCollector.ScanSources(states[i]);

            if (!hasBuilt || diff.HasChanges || MatchesRequested(projects[i], requestedProjectPaths))
            {
                dirty[i] = true;
                dirtyProjectCount++;
                singleDirtyIndex = i;
                changedFiles.AddRange(diff.ChangedPaths);
            }
        }

        PropagateDirty(dirty);

        if (hasBuilt && dirtyProjectCount == 0)
        {
            var ms = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
            return new(true, "Cached", null, [], ms, SnapshotAssemblies(), false, null, null);
        }

        string? encNote = null;

        if (attemptEnc && hasBuilt && dirtyProjectCount == 1 && resolveLoadedAssembly != null)
        {
            var encResult = TryApplyTierAEnc(singleDirtyIndex, resolveLoadedAssembly, startTicks, out encNote);

            if (encResult != null)
                return encResult;
        }

        return CompileTierB(dirty, [.. changedFiles], encNote, startTicks);
    }

    /// <summary>Disposes retained EnC baseline metadata streams.</summary>
    public void Dispose()
    {
        for (var i = 0; i < states.Length; i++)
            states[i].DisposeBaseline();
    }

    private WorkbenchCompiledBundle? TryApplyTierAEnc(
        int projectIndex,
        Func<string, Assembly?> resolveLoadedAssembly,
        long startTicks,
        out string? note)
    {
        note = null;
        var state = states[projectIndex];

        if (!MetadataUpdater.IsSupported)
        {
            note = "MetadataUpdater.IsSupported is false; routed to warm Tier B CollectibleAlc.";
            return null;
        }

        if (state.Baseline == null || state.Compilation == null || state.Generators.Length > 0)
        {
            note = "Project lacks an EnC baseline or uses source generators; routed to Tier B CollectibleAlc.";
            return null;
        }

        if (state.LastScan.Added.Length > 0 || state.LastScan.Removed.Length > 0 || state.LastScan.Modified.Length != 1)
        {
            note = "Tier A EnC requires 1 modified file with no additions/deletions; routed to Tier B.";
            return null;
        }

        var loadedAsm = resolveLoadedAssembly(state.Project.AssemblyName);

        if (loadedAsm == null)
        {
            note = "Target assembly is not loaded; routed to Tier B CollectibleAlc.";
            return null;
        }

        var filePath = state.LastScan.Modified[0];
        var oldEntry = state.Sources[filePath];
        var newSource = File.ReadAllText(filePath, Encoding.UTF8);
        var newTree = CSharpSyntaxTree.ParseText(
            SourceText.From(newSource, Encoding.UTF8, SourceHashAlgorithm.Sha256), ParseOptions, filePath);
        var nextCompilation = state.Compilation.ReplaceSyntaxTree(oldEntry.Tree, newTree);

        if (HasErrors(nextCompilation))
            return null;

        var oldModel = state.Compilation.GetSemanticModel(oldEntry.Tree);
        var newModel = nextCompilation.GetSemanticModel(newTree);

        if (!WorkbenchEncValidator.TryCollectMethodBodyEdits(
            oldEntry.Text, newSource, oldModel, newModel, out var semanticEdits, out note))
            return null;

        using var metadata = new MemoryStream();
        using var il = new MemoryStream();
        using var pdb = new MemoryStream();
        var emit = nextCompilation.EmitDifference(state.Baseline, semanticEdits, static _ => false, metadata, il, pdb);

        if (!emit.Success || emit.Baseline == null)
        {
            note = "Roslyn EmitDifference did not succeed; routed to Tier B CollectibleAlc.";
            return null;
        }

        try
        {
            MetadataUpdater.ApplyUpdate(loadedAsm, metadata.ToArray(), il.ToArray(), pdb.ToArray());
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            note = $"MetadataUpdater rejected collectible assembly ({ex.GetType().Name}: {ex.Message}); routed to Tier B.";
            return null;
        }

        var info = new FileInfo(filePath);
        var updatedSource = new WorkbenchCachedSource(filePath, info.LastWriteTimeUtc.Ticks, info.Length, newSource, newTree);
        state.CommitEnc(filePath, updatedSource, nextCompilation, emit.Baseline);

        var elapsedMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
        return new(true, "EnC", state.Project.AssemblyName, [filePath], elapsedMs, SnapshotAssemblies(), true, null, null);
    }

    private WorkbenchCompiledBundle CompileTierB(
        bool[] dirty,
        string[] changedFiles,
        string? encNote,
        long startTicks)
    {
        string? primaryChanged = null;

        for (var i = 0; i < projects.Length; i++)
        {
            if (!dirty[i])
                continue;

            primaryChanged ??= projects[i].AssemblyName;

            if (!CompileSingleProject(states[i], out var error))
            {
                var failMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
                return new(false, "Error", projects[i].AssemblyName, changedFiles, failMs, [], false, encNote, error);
            }
        }

        hasBuilt = true;
        var elapsedMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
        return new(true, "CollectibleAlc", primaryChanged, changedFiles, elapsedMs, SnapshotAssemblies(), false, encNote, null);
    }

    private bool CompileSingleProject(WorkbenchCompilerProjectState state, out string? error)
    {
        var scan = state.LastScan;
        var nextSources = new Dictionary<string, WorkbenchCachedSource>(state.Sources, StringComparer.OrdinalIgnoreCase);

        if (state.Compilation == null)
        {
            List<SyntaxTree> trees = [];
            var usingsTree = BuildGlobalUsingsTree(state.Project);

            if (usingsTree != null)
                trees.Add(usingsTree);

            foreach (var file in WorkbenchReferenceCollector.EnumerateSourceFiles(state.Project.ProjectDirectory))
            {
                var entry = ParseSourceFile(file);
                nextSources[file] = entry;
                trees.Add(entry.Tree);
            }

            var compilation = CSharpCompilation.Create(
                state.Project.AssemblyName, trees, BuildReferencesFor(state.Project), BaseCompilationOptions);
            return FinalizeAndEmit(state, compilation, nextSources, out error);
        }

        var updated = state.Compilation;

        for (var i = 0; i < scan.Removed.Length; i++)
        {
            if (nextSources.Remove(scan.Removed[i], out var removed))
                updated = updated.RemoveSyntaxTrees(removed.Tree);
        }

        for (var i = 0; i < scan.Modified.Length; i++)
        {
            var path = scan.Modified[i];
            var oldEntry = nextSources[path];
            var newEntry = ParseSourceFile(path);
            nextSources[path] = newEntry;
            updated = updated.ReplaceSyntaxTree(oldEntry.Tree, newEntry.Tree);
        }

        for (var i = 0; i < scan.Added.Length; i++)
        {
            var path = scan.Added[i];
            var newEntry = ParseSourceFile(path);
            nextSources[path] = newEntry;
            updated = updated.AddSyntaxTrees(newEntry.Tree);
        }

        updated = updated.WithReferences(BuildReferencesFor(state.Project));
        return FinalizeAndEmit(state, updated, nextSources, out error);
    }

    private bool FinalizeAndEmit(
        WorkbenchCompilerProjectState state,
        CSharpCompilation baseCompilation,
        Dictionary<string, WorkbenchCachedSource> nextSources,
        out string? error)
    {
        var emitCompilation = baseCompilation;

        if (state.Generators.Length > 0)
        {
            var driver = CSharpGeneratorDriver.Create(state.Generators, parseOptions: ParseOptions);
            driver.RunGeneratorsAndUpdateCompilation(baseCompilation, out var generated, out _);
            emitCompilation = (CSharpCompilation)generated;
        }

        using var peStream = new MemoryStream();
        using var pdbStream = new MemoryStream();
        var emitResult = emitCompilation.Emit(
            peStream, pdbStream, options: new(debugInformationFormat: DebugInformationFormat.PortablePdb));

        if (!emitResult.Success)
        {
            var errors = emitResult.Diagnostics
                .Where(static d => d.Severity == DiagnosticSeverity.Error)
                .Select(static d => d.ToString());
            error = $"Compilation of '{state.Project.AssemblyName}' failed:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}";
            return false;
        }

        state.CommitEmission(baseCompilation, emitCompilation, nextSources, peStream.ToArray(), pdbStream.ToArray());
        error = null;
        return true;
    }

    private MetadataReference[] BuildReferencesFor(WorkbenchReloadableProject project)
    {
        List<MetadataReference> refs = [.. baseReferences];
        HashSet<int> visited = [];
        Queue<string> pending = new();

        for (var i = 0; i < project.DependsOnReloadable.Length; i++)
            pending.Enqueue(project.DependsOnReloadable[i]);

        while (pending.Count > 0)
        {
            var depName = pending.Dequeue();

            if (!indexByName.TryGetValue(depName, out var depIdx) || !visited.Add(depIdx))
                continue;

            if (states[depIdx].EmittedReference is { } emittedRef)
                refs.Add(emittedRef);

            var nested = projects[depIdx].DependsOnReloadable;

            for (var n = 0; n < nested.Length; n++)
                pending.Enqueue(nested[n]);
        }

        return [.. refs];
    }

    private void PropagateDirty(bool[] dirty)
    {
        for (var i = 0; i < projects.Length; i++)
        {
            if (dirty[i])
                continue;

            var deps = projects[i].DependsOnReloadable;

            for (var d = 0; d < deps.Length; d++)
            {
                if (indexByName.TryGetValue(deps[d], out var depIdx) && dirty[depIdx])
                {
                    dirty[i] = true;
                    break;
                }
            }
        }
    }

    private WorkbenchCompiledAssembly[] SnapshotAssemblies()
    {
        var result = new WorkbenchCompiledAssembly[states.Length];

        for (var i = 0; i < states.Length; i++)
            result[i] = new(states[i].Project.AssemblyName, states[i].PeBytes, states[i].PdbBytes);

        return result;
    }

    private static WorkbenchCachedSource ParseSourceFile(string path)
    {
        var info = new FileInfo(path);
        var text = File.ReadAllText(path, Encoding.UTF8);
        var tree = CSharpSyntaxTree.ParseText(
            SourceText.From(text, Encoding.UTF8, SourceHashAlgorithm.Sha256), ParseOptions, path);
        return new(path, info.LastWriteTimeUtc.Ticks, info.Length, text, tree);
    }

    private static SyntaxTree? BuildGlobalUsingsTree(WorkbenchReloadableProject project)
    {
        if (project.GlobalUsings.Length == 0 && project.StaticUsings.Length == 0)
            return null;

        var sb = new StringBuilder();

        for (var i = 0; i < project.GlobalUsings.Length; i++)
            sb.Append("global using ").Append(project.GlobalUsings[i]).AppendLine(";");

        for (var i = 0; i < project.StaticUsings.Length; i++)
            sb.Append("global using static ").Append(project.StaticUsings[i]).AppendLine(";");

        return CSharpSyntaxTree.ParseText(
            SourceText.From(sb.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256),
            ParseOptions,
            project.AssemblyName + ".GlobalUsings.g.cs");
    }

    private static bool MatchesRequested(WorkbenchReloadableProject project, ReadOnlySpan<string> requested)
    {
        if (requested.IsEmpty)
            return false;

        var projDir = Path.GetFullPath(project.ProjectDirectory);

        for (var i = 0; i < requested.Length; i++)
        {
            var item = requested[i].Trim();

            if (item.Length == 0)
                continue;

            if (string.Equals(item, project.AssemblyName, StringComparison.OrdinalIgnoreCase))
                return true;

            var full = Path.GetFullPath(item);

            if (string.Equals(full, projDir, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(projDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetFileNameWithoutExtension(full), project.AssemblyName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool HasErrors(CSharpCompilation compilation)
    {
        foreach (var diagnostic in compilation.GetDiagnostics())
        {
            if (diagnostic.Severity == DiagnosticSeverity.Error)
                return true;
        }

        return false;
    }
}
