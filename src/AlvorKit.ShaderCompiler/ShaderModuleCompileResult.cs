namespace AlvorKit;

/// <summary>Compiled artifacts, discovered entry points, and transitive dependency files for one Slang module.</summary>
public record ShaderModuleCompileResult(
    IReadOnlyList<ShaderEntryPointInfo> EntryPoints,
    IReadOnlyList<ShaderCompiledArtifact> Artifacts,
    IReadOnlyList<string> DependencyFiles,
    string Diagnostics);
