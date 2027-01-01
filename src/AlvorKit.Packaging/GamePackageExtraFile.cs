namespace AlvorKit;

/// <summary>Maps an explicit extra file into the packaged artifact directory, optionally restricted to one runtime.</summary>
/// <param name="SourcePath">Repository-relative source file path.</param>
/// <param name="TargetPath">Artifact-relative destination file path.</param>
/// <param name="Runtime">Optional target runtime identifier (for example <c>win-x64</c>); null copies into every runtime.</param>
public record GamePackageExtraFile(string SourcePath, string TargetPath, string? Runtime)
{
    /// <summary>Maps an explicit extra file into every target runtime artifact directory.</summary>
    public GamePackageExtraFile(string sourcePath, string targetPath) : this(sourcePath, targetPath, null) { }
}
