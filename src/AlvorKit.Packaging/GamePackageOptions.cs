namespace AlvorKit;

/// <summary>Parsed immutable options for a <c>Package</c> execution.</summary>
/// <param name="Runtimes">Explicit runtime identifiers to build, or empty to use each artifact's defaults.</param>
/// <param name="CurrentOnly">True to publish only for the current host runtime identifier.</param>
/// <param name="Artifacts">Explicit artifact names to build, or empty to build all artifacts in the spec.</param>
/// <param name="OutputDirectory">Optional output root directory override (defaults to <c>&lt;repo&gt;/dist</c>).</param>
/// <param name="CreateArchive">True to emit distributable <c>.zip</c>/<c>.tar.gz</c> archives alongside output folders.</param>
/// <param name="Verify">True to fail when undeclared loose files appear in packaged output.</param>
/// <param name="NoClean">True to preserve unrelated folders in the output root.</param>
/// <param name="StripSymbols">True to pass <c>DebugType=None</c> instead of <c>DebugType=embedded</c>.</param>
/// <param name="Verbose">True to show full <c>dotnet</c> publish output.</param>
internal record GamePackageOptions(
    IReadOnlyList<string> Runtimes,
    bool CurrentOnly,
    IReadOnlyList<string> Artifacts,
    string? OutputDirectory,
    bool CreateArchive,
    bool Verify,
    bool NoClean,
    bool StripSymbols,
    bool Verbose);
