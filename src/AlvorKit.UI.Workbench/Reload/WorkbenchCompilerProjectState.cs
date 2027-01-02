namespace AlvorKit;

/// <summary>Retains cached source syntax trees, warm Roslyn compilation, and EnC baseline for one reloadable project.</summary>
/// <param name="project">Project metadata descriptor.</param>
/// <param name="generators">Cached Roslyn source generators attached to this project.</param>
internal class WorkbenchCompilerProjectState(WorkbenchReloadableProject project, ISourceGenerator[] generators)
{
    private readonly Dictionary<string, WorkbenchCachedSource> sources = [with(StringComparer.OrdinalIgnoreCase)];
    private CompilationArtifact artifact;
    private BaselineArtifact enc;
    private WorkbenchSourceScan lastScan;

    internal WorkbenchReloadableProject Project => project;
    internal ISourceGenerator[] Generators => generators;
    internal Dictionary<string, WorkbenchCachedSource> Sources => sources;
    internal CSharpCompilation? Compilation => artifact.Compilation;
    internal MetadataReference? EmittedReference => artifact.EmittedReference;
    internal byte[] PeBytes => artifact.PeBytes ?? [];
    internal byte[] PdbBytes => artifact.PdbBytes ?? [];
    internal EmitBaseline? Baseline => enc.Baseline;
    internal WorkbenchSourceScan LastScan { get => lastScan; set => lastScan = value; }

    /// <summary>Commits a freshly emitted PE/PDB image, compilation, and EnC baseline for this project.</summary>
    internal void CommitEmission(
        CSharpCompilation baseCompilation,
        CSharpCompilation emitCompilation,
        Dictionary<string, WorkbenchCachedSource> nextSources,
        byte[] peBytes,
        byte[] pdbBytes)
    {
        sources.Clear();

        foreach (var pair in nextSources)
            sources[pair.Key] = pair.Value;

        artifact.Compilation = baseCompilation;
        artifact.PeBytes = peBytes;
        artifact.PdbBytes = pdbBytes;
        artifact.EmittedReference = MetadataReference.CreateFromImage(peBytes);
        ResetBaseline(emitCompilation, peBytes);
    }

    /// <summary>Commits one Tier A EnC delta edit against the active compilation and baseline.</summary>
    internal void CommitEnc(
        string filePath,
        WorkbenchCachedSource updatedSource,
        CSharpCompilation nextCompilation,
        EmitBaseline nextBaseline)
    {
        sources[filePath] = updatedSource;
        artifact.Compilation = nextCompilation;
        enc.Baseline = nextBaseline;
    }

    /// <summary>Releases retained EnC metadata and PE reader streams.</summary>
    internal void DisposeBaseline()
    {
        enc.Baseline = null;
        enc.PeReader?.Dispose();
        enc.PeReader = null;
        enc.ModuleMetadata?.Dispose();
        enc.ModuleMetadata = null;
    }

    private void ResetBaseline(CSharpCompilation emitCompilation, byte[] emittedPe)
    {
        DisposeBaseline();

        try
        {
            var image = ImmutableArray.Create(emittedPe);
            enc.ModuleMetadata = ModuleMetadata.CreateFromImage(image);
            enc.PeReader = new(image);
            var reader = enc.PeReader;
            enc.Baseline = EmitBaseline.CreateInitialBaseline(
                emitCompilation,
                enc.ModuleMetadata,
                static _ => default,
                handle => ReadLocalSignature(reader, handle),
                true);
        }
        catch
        {
            DisposeBaseline();
        }
    }

    private static StandaloneSignatureHandle ReadLocalSignature(PEReader reader, MethodDefinitionHandle method)
    {
        var def = reader.GetMetadataReader().GetMethodDefinition(method);
        return def.RelativeVirtualAddress == 0 ? default : reader.GetMethodBody(def.RelativeVirtualAddress).LocalSignature;
    }

    private struct CompilationArtifact
    {
        public CSharpCompilation? Compilation;
        public MetadataReference? EmittedReference;
        public byte[]? PeBytes;
        public byte[]? PdbBytes;
    }

    private struct BaselineArtifact
    {
        public ModuleMetadata? ModuleMetadata;
        public PEReader? PeReader;
        public EmitBaseline? Baseline;
    }
}
