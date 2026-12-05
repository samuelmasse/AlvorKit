namespace AlvorKit;

/// <summary>Configures one local loopback AlvorBridge host.</summary>
/// <param name="Name">Human-readable application name advertised in the session manifest and UI.</param>
/// <param name="Port">First loopback TCP port to try, or zero to select an OS-assigned ephemeral port.</param>
/// <param name="PortCount">Number of consecutive ports starting at <paramref name="Port"/> to try when binding.</param>
/// <param name="DiscoveryDirectory">Directory where per-session discovery manifests are stored.</param>
public record BridgeHostOptions(string Name, int Port, int PortCount, string DiscoveryDirectory)
{
    /// <summary>Default starting loopback port used when no explicit port is supplied.</summary>
    public const int DefaultStartPort = 27750;

    /// <summary>Default number of consecutive ports tried when claiming a default loopback port.</summary>
    public const int DefaultPortCount = 32;

    /// <summary>Creates options using the default sequential port range and per-user discovery directory.</summary>
    public BridgeHostOptions(string name) : this(name, DefaultStartPort, DefaultPortCount, BridgeDiscovery.DefaultDirectory) { }

    /// <summary>Creates options targeting one exact port (or zero for an OS-assigned ephemeral port).</summary>
    public BridgeHostOptions(string name, int port) : this(name, port, 1, BridgeDiscovery.DefaultDirectory) { }

    /// <summary>Creates options targeting one exact port (or zero for ephemeral) with an explicit discovery directory.</summary>
    public BridgeHostOptions(string name, int port, string discoveryDirectory) : this(name, port, 1, discoveryDirectory) { }
}
