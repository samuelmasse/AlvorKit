namespace AlvorKit;

/// <summary>Response payload returned by <c>POST /api/scopes/{id}/ui/interact</c>.</summary>
/// <param name="Action">Executed or resolved semantic action name.</param>
/// <param name="Executed">Whether a registered <see cref="IBridgeUiInputDriver"/> executed the pointer input in-process.</param>
/// <param name="EntId">Opaque AlvorBridge Ent identifier of the matched UI node.</param>
/// <param name="NodePath">Slash-delimited hierarchy path from the owning surface root to the matched node.</param>
/// <param name="UiKey">Optional semantic UI key assigned to the matched node.</param>
/// <param name="Center">Resolved physical canvas center coordinates <c>[x, y]</c>.</param>
/// <param name="ScreenRect">Resolved physical canvas bounds <c>[x, y, width, height]</c>.</param>
public record BridgeUiInteractResult(
    string Action,
    bool Executed,
    string EntId,
    string NodePath,
    string? UiKey,
    float[] Center,
    float[] ScreenRect);
