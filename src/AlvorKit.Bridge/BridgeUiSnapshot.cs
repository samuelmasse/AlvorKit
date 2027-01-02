namespace AlvorKit;

/// <summary>Wire-safe snapshot of live UI surfaces, resolved layout geometry, and interaction state for a scope.</summary>
/// <param name="ScopeId">Requested injector scope identifier.</param>
/// <param name="UiScopeId">Injector scope identifier that owns the inspected UI runtime and Ent table entries.</param>
/// <param name="ScopeType">Full CLR name of the requested scope type.</param>
/// <param name="ScopeLabel">Optional diagnostic label attached to the requested scope.</param>
/// <param name="Lifecycle">Lifecycle state name of the requested scope.</param>
/// <param name="HasUi">Whether an active UI runtime was found on this scope or an ancestor scope.</param>
/// <param name="HasFrameCapture">Whether a live framebuffer backdrop is available via <c>/frame.bmp</c>.</param>
/// <param name="CanvasWidth">Window framebuffer width in physical pixels.</param>
/// <param name="CanvasHeight">Window framebuffer height in physical pixels.</param>
/// <param name="MousePosition">Current pointer position in physical pixels, or null when unavailable.</param>
/// <param name="HoveredEntId">Bridge identifier of the currently hovered UI Ent, if any.</param>
/// <param name="FocusedEntId">Bridge identifier of the currently focused UI Ent, if any.</param>
/// <param name="TotalNodes">Total active UI nodes across all surfaces.</param>
/// <param name="Surfaces">Active UI surfaces ordered by ascending draw order.</param>
public record BridgeUiSnapshot(
    long ScopeId,
    long UiScopeId,
    string ScopeType,
    string? ScopeLabel,
    string Lifecycle,
    bool HasUi,
    bool HasFrameCapture,
    int CanvasWidth,
    int CanvasHeight,
    float[]? MousePosition,
    string? HoveredEntId,
    string? FocusedEntId,
    int TotalNodes,
    BridgeUiSurface[] Surfaces);

/// <summary>Wire-safe metadata and ordered node list for one live UI surface.</summary>
/// <param name="Index">Zero-based surface draw index.</param>
/// <param name="Name">Human-readable surface name.</param>
/// <param name="Order">Surface draw and hit-test order.</param>
/// <param name="Scale">Physical pixels per logical UI unit.</param>
/// <param name="Viewport">Physical viewport rectangle <c>[x, y, width, height]</c>.</param>
/// <param name="LogicalSize">Logical surface size <c>[width, height]</c>.</param>
/// <param name="NodeCount">Number of active UI nodes on this surface.</param>
/// <param name="Nodes">Traversed UI nodes in back-to-front draw order.</param>
public record BridgeUiSurface(
    int Index,
    string Name,
    float Order,
    float Scale,
    float[] Viewport,
    float[] LogicalSize,
    int NodeCount,
    BridgeUiNode[] Nodes);

/// <summary>Wire-safe layout box, visual summary, and state tags for one UI Ent.</summary>
/// <param name="Id">Stable AlvorBridge Ent identifier within <see cref="BridgeUiSnapshot.UiScopeId"/>.</param>
/// <param name="ParentId">Parent UI Ent identifier, or null for the surface root.</param>
/// <param name="Depth">Zero-based tree depth under the surface root.</param>
/// <param name="DrawOrder">Zero-based back-to-front draw sequence index within the surface.</param>
/// <param name="Label">Human-readable node label.</param>
/// <param name="Kind">Semantic node kind (Root, Button, Text, Image, Custom, Panel, Container, Box).</param>
/// <param name="Text">Resolved text content, if non-empty.</param>
/// <param name="Rect">Resolved logical bounds <c>[x, y, width, height]</c>.</param>
/// <param name="ScreenRect">Resolved physical canvas bounds <c>[x, y, width, height]</c>.</param>
/// <param name="Padding">Non-zero logical padding <c>[left, top, right, bottom]</c>, or null when zero.</param>
/// <param name="Margin">Non-zero logical margin <c>[left, top, right, bottom]</c>, or null when zero.</param>
/// <param name="Color">Non-transparent background fill <c>[r, g, b, a]</c>, or null when transparent.</param>
/// <param name="Layout">Inner layout direction name, if non-default.</param>
/// <param name="Alignment">Alignment description, if set.</param>
/// <param name="States">Active interaction and rendering state tags.</param>
/// <param name="ChildCount">Active child node count.</param>
/// <param name="UiKey">Optional semantic UI key assigned to this node, or null when unset.</param>
public record BridgeUiNode(
    string Id,
    string? ParentId,
    int Depth,
    int DrawOrder,
    string Label,
    string Kind,
    string? Text,
    float[] Rect,
    float[] ScreenRect,
    float[]? Padding,
    float[]? Margin,
    float[]? Color,
    string? Layout,
    string? Alignment,
    string[] States,
    int ChildCount,
    string? UiKey);
