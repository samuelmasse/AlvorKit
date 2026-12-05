namespace AlvorKit;

/// <summary>Attaches AlvorBridge live scope inspection to an application's root scope.</summary>
/// <param name="options">Loopback binding and session naming options for the bridge host.</param>
public class BridgeSetup(BridgeHostOptions options) : IRootSetup
{
    /// <summary>Creates a bridge setup using the default sequential loopback port range.</summary>
    public BridgeSetup(string name) : this(new BridgeHostOptions(name)) { }

    /// <summary>Creates a bridge setup targeting one exact loopback port (or zero for an OS-assigned ephemeral port).</summary>
    public BridgeSetup(string name, int port) : this(new BridgeHostOptions(name, port)) { }

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        var graph = root.Get<InjectorScopeGraph>();
        graph.Label(root, options.Name);

        var host = new BridgeHost(graph, options);
        root.Add(host);
        root.Get<RootScripts>().Add(root.Get<RootBridgeScript>());
    }
}
