namespace AlvorKit;

/// <summary>Describes a resolved UI element target for agent inspection and interaction.</summary>
/// <param name="Label">Human-readable label or text identifying the UI element.</param>
/// <param name="UiKey">Optional stable UI key associated with the element.</param>
/// <param name="Center">Center point of the element in client window coordinates.</param>
/// <param name="ScreenRect">Bounding rectangle of the element in client window coordinates.</param>
/// <param name="Kind">Short kind or widget classification name for the element.</param>
public readonly record struct AgentUiTarget(
    string Label,
    string? UiKey,
    Vec2 Center,
    Box2 ScreenRect,
    string Kind);
