namespace AlvorKit;

/// <summary>One visible UI node located by <see cref="BridgeUiLocator"/>.</summary>
/// <param name="SurfaceIndex">Zero-based index of the owning UI surface in <see cref="BridgeUiCapture.Surfaces"/>.</param>
/// <param name="SurfaceName">Human-readable name of the owning UI surface.</param>
/// <param name="NodePath">Slash-delimited node path from the owning surface root to the located node.</param>
/// <param name="Node">Captured node geometry, label, key, text, and state metadata.</param>
/// <param name="Interactive">Whether the located node is an interactive target.</param>
public readonly record struct BridgeUiLocatedNode(
    int SurfaceIndex,
    string SurfaceName,
    string NodePath,
    BridgeUiNodeCapture Node,
    bool Interactive)
{
    /// <summary>Gets the physical canvas center coordinates of the located node.</summary>
    public Vec2 ScreenCenter => (Node.ScreenRect.Min + Node.ScreenRect.Max) * 0.5f;
}
