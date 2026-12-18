namespace AlvorKit;

/// <summary>Parsed immutable options for a <c>PackageAndRun</c> execution.</summary>
/// <param name="Artifact">Selected artifact name to package and run.</param>
/// <param name="OutputDirectory">Optional package output root override (defaults to <c>&lt;repo&gt;/dist</c>).</param>
/// <param name="Verify">True to fail if undeclared loose files appear in the packaged output.</param>
/// <param name="Detach">True to exit immediately after starting the packaged process without waiting.</param>
/// <param name="Verbose">True to show full <c>dotnet</c> publish output.</param>
/// <param name="ForwardedArguments">Optional arguments forwarded to the packaged executable after <c>--</c>.</param>
internal record GamePackageRunOptions(
    string Artifact,
    string? OutputDirectory,
    bool Verify,
    bool Detach,
    bool Verbose,
    IReadOnlyList<string> ForwardedArguments);
