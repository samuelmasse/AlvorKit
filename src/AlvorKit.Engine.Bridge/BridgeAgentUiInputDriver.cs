namespace AlvorKit;

/// <summary>Executes semantic AlvorBridge pointer interactions directly through <see cref="IAgentWindowHost"/>.</summary>
/// <param name="agentHost">Active window host providing deterministic pointer movement and clicks.</param>
internal class BridgeAgentUiInputDriver(IAgentWindowHost agentHost) : IBridgeUiInputDriver
{
    /// <inheritdoc />
    public bool TryHover(Vec2 screenPosition, out string? error)
    {
        agentHost.HoverPointer(screenPosition);
        error = null;
        return true;
    }

    /// <inheritdoc />
    public bool TryClick(Vec2 screenPosition, out string? error)
    {
        agentHost.ClickPointer(screenPosition);
        error = null;
        return true;
    }
}
