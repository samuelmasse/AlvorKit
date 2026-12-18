namespace AlvorKit;

/// <summary>Maps an explicit extra file into the packaged artifact directory.</summary>
/// <param name="SourcePath">Repository-relative source file path.</param>
/// <param name="TargetPath">Artifact-relative destination file path.</param>
public record GamePackageExtraFile(string SourcePath, string TargetPath);
