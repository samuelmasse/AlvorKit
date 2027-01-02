namespace AlvorKit;

/// <summary>Per-project discovery manifest written by a live <see cref="WorkbenchServer"/> for CLI and <c>alvd</c> discovery.</summary>
/// <param name="SessionId">Unique session identifier for this running workbench daemon.</param>
/// <param name="Name">Human-readable workbench application name.</param>
/// <param name="RepoRoot">Absolute repository root path.</param>
/// <param name="ProjectPath">Canonical path to the entry story project file.</param>
/// <param name="ProcessId">OS process ID hosting this workbench daemon.</param>
/// <param name="Port">Bound loopback TCP port.</param>
/// <param name="Url">Base loopback HTTP URL such as <c>http://127.0.0.1:27800</c>.</param>
/// <param name="Token">Per-session capability token required for mutating <c>POST</c> requests.</param>
/// <param name="BaseFingerprint">Tier C <see cref="SHA256"/> fingerprint of the pinned base assemblies.</param>
/// <param name="StartedUtc">UTC timestamp when this daemon started listening.</param>
public record WorkbenchManifest(
    string SessionId,
    string Name,
    string RepoRoot,
    string ProjectPath,
    int ProcessId,
    int Port,
    string Url,
    string Token,
    string BaseFingerprint,
    DateTimeOffset StartedUtc);
