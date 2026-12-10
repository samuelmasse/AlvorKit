namespace AlvorKit;

/// <summary>Sample composite arena source simulating UI multi-surface arena discovery in AlvorBridge.</summary>
public class BridgeTestArenaSource(string name, IEntArena arena) : IEntArenaSource
{
    /// <inheritdoc />
    public void CopyArenas(List<EntArenaEntry> destination) => destination.Add(new(name, arena));
}
