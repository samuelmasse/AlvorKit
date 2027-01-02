namespace AlvorKit;

/// <summary>Optional dev-only pointer input driver used by <c>POST /api/scopes/{id}/ui/interact</c>.</summary>
public interface IBridgeUiInputDriver
{
    /// <summary>Moves the host pointer to <paramref name="screenPosition"/> in physical window pixels.</summary>
    bool TryHover(Vec2 screenPosition, out string? error);

    /// <summary>Moves the host pointer to <paramref name="screenPosition"/> and clicks the primary button.</summary>
    bool TryClick(Vec2 screenPosition, out string? error);
}
