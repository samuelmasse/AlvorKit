namespace AlvorKit;

/// <summary>Result of one warm compilation or EnC delta pass over reloadable workbench projects.</summary>
/// <param name="Ok">Whether compilation and optional EnC application succeeded.</param>
/// <param name="Tier">Reload tier executed (<c>EnC</c>, <c>CollectibleAlc</c>, <c>Cached</c>, or <c>Error</c>).</param>
/// <param name="ChangedAssembly">Primary assembly rebuilt or patched, when applicable.</param>
/// <param name="ChangedFiles">Source file paths modified since the previous build.</param>
/// <param name="DurationMs">Total elapsed compile/reload time in milliseconds.</param>
/// <param name="Assemblies">Compiled PE/PDB images for all reloadable projects in topological order.</param>
/// <param name="EncApplied">Whether a Tier A EnC metadata update was applied in place without swapping ALCs.</param>
/// <param name="EncNote">Diagnostic note explaining why Tier A EnC was skipped or fell back to Tier B, when applicable.</param>
/// <param name="Error">Formatted compiler or runtime error text when <paramref name="Ok"/> is <see langword="false"/>.</param>
public record WorkbenchCompiledBundle(
    bool Ok,
    string Tier,
    string? ChangedAssembly,
    string[] ChangedFiles,
    double DurationMs,
    WorkbenchCompiledAssembly[] Assemblies,
    bool EncApplied,
    string? EncNote,
    string? Error);
