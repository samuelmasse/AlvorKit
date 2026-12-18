namespace AlvorKit;

/// <summary>Maps one compiled assembly file from a build output into a packaged mod directory.</summary>
/// <param name="SourcePath">Repository-relative path to the compiled assembly file.</param>
/// <param name="TargetFileName">Destination filename inside the packaged mod folder.</param>
public record GameModAssemblySpec(string SourcePath, string TargetFileName);
