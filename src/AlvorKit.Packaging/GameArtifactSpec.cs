namespace AlvorKit;

/// <summary>Describes one distributable executable artifact produced by a game package script.</summary>
/// <param name="Name">Artifact identifier and output subfolder name under <c>dist/&lt;rid&gt;/</c>.</param>
/// <param name="ProjectPath">Repository-relative path to the executable <c>.csproj</c> file.</param>
/// <param name="ExecutableName">Published executable base filename without platform extension.</param>
/// <param name="Runtimes">Target runtime identifiers published by default for this artifact.</param>
/// <param name="ResourceDirectory">Optional repository-relative base resource directory copied into the artifact folder.</param>
/// <param name="Mods">Optional built-in mods packaged as <c>Mods/&lt;Name&gt;/</c> plus <c>Load.txt</c>.</param>
/// <param name="ExtraFiles">Optional explicit extra files copied into the artifact directory.</param>
/// <param name="IsConsole">True for console executables such as dedicated servers; false for desktop <c>WinExe</c> games.</param>
/// <param name="StripSymbols">True to emit <c>DebugType=None</c>; false to embed symbols inside the single-file binary.</param>
/// <param name="CompressSingleFile">True to enable single-file assembly compression during publish.</param>
public record GameArtifactSpec(
    string Name,
    string ProjectPath,
    string ExecutableName,
    IReadOnlyList<string> Runtimes,
    string? ResourceDirectory,
    IReadOnlyList<GameModSpec> Mods,
    IReadOnlyList<GamePackageExtraFile> ExtraFiles,
    bool IsConsole,
    bool StripSymbols,
    bool CompressSingleFile)
{
    /// <summary>Creates a standard desktop single-file artifact specification.</summary>
    public static GameArtifactSpec Desktop(string name, string projectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        return new(name, projectPath, name, GamePackageRuntimes.Desktop, null, [], [], false, false, true);
    }

    /// <summary>Creates a dedicated server console single-file artifact specification.</summary>
    public static GameArtifactSpec Server(string name, string projectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        return new(name, projectPath, name, GamePackageRuntimes.Server, null, [], [], true, false, true);
    }
}
