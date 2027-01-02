namespace AlvorKit;

/// <summary>Configuration options for <see cref="WorkbenchServer"/> loopback binding, manifests, and retention limits.</summary>
/// <param name="Name">Human-readable session name published in the manifest and status payloads.</param>
/// <param name="RepoRoot">Absolute repository root directory.</param>
/// <param name="ProjectPath">Canonical path to the entry story project file.</param>
/// <param name="BaseFingerprint">Tier C <see cref="SHA256"/> fingerprint of the pinned base assemblies.</param>
/// <param name="Port">First loopback TCP port to bind, or <c>0</c> for an OS-assigned ephemeral port.</param>
/// <param name="PortCount">Number of sequential ports to probe starting at <paramref name="Port"/>.</param>
/// <param name="ManifestDirectory">Directory receiving the discovery manifest JSON file.</param>
/// <param name="IdleTimeout">Idle duration before automatic daemon shutdown (zero disables auto-shutdown).</param>
/// <param name="HistoryCapacity">Maximum rendered frames retained in the in-memory ring buffer.</param>
/// <param name="VerifyCacheCapacity">Maximum verify-run contact sheets retained in memory.</param>
public record WorkbenchServerOptions(
    string Name,
    string RepoRoot,
    string ProjectPath,
    string BaseFingerprint,
    int Port,
    int PortCount,
    string ManifestDirectory,
    TimeSpan IdleTimeout,
    int HistoryCapacity,
    int VerifyCacheCapacity)
{
    /// <summary>Default starting loopback port for resident workbench daemons.</summary>
    public const int DefaultPort = 27800;
    /// <summary>Default sequential port probe span (<c>27800..27831</c>).</summary>
    public const int DefaultPortCount = 32;
    /// <summary>Default frame history ring buffer capacity.</summary>
    public const int DefaultHistoryCapacity = 30;
    /// <summary>Default verify contact-sheet cache capacity.</summary>
    public const int DefaultVerifyCacheCapacity = 10;

    /// <summary>Default idle auto-shutdown timeout (15 minutes).</summary>
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(15);

    /// <summary>Creates server options using standard loopback port range, manifest directory, and retention limits.</summary>
    public WorkbenchServerOptions(string name, string repoRoot, string projectPath, string baseFingerprint)
        : this(
            name, repoRoot, projectPath, baseFingerprint,
            DefaultPort, DefaultPortCount, WorkbenchManifestStore.DefaultDirectory,
            DefaultIdleTimeout, DefaultHistoryCapacity, DefaultVerifyCacheCapacity) { }

    /// <summary>Creates server options with explicit port, port count, and manifest directory (ideal for tests).</summary>
    public WorkbenchServerOptions(
        string name,
        string repoRoot,
        string projectPath,
        string baseFingerprint,
        int port,
        int portCount,
        string manifestDirectory)
        : this(
            name, repoRoot, projectPath, baseFingerprint,
            port, portCount, manifestDirectory,
            DefaultIdleTimeout, DefaultHistoryCapacity, DefaultVerifyCacheCapacity) { }
}
