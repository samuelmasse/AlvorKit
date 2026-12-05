namespace AlvorKit;

/// <summary>Owns an active AlvorBridge host for the lifetime of a root engine session.</summary>
/// <param name="host">Loopback AlvorBridge HTTP and SSE host.</param>
/// <param name="log">Root application log used to announce the bound loopback URL.</param>
[Root]
public class RootBridgeScript(BridgeHost host, Log log) : Script
{
    /// <inheritdoc />
    public override void Load()
    {
        var session = host.Start();
        log.Info("AlvorBridge {0} {1} (session {2})", session.Name, session.Url, session.SessionId);
    }

    /// <inheritdoc />
    public override void Unload() => host.Dispose();
}
