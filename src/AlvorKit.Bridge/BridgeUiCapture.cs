namespace AlvorKit;

/// <summary>Optional dev-only UI hierarchy and layout provider for AlvorBridge UI Debug View.</summary>
public interface IBridgeUiView
{
    /// <summary>Returns whether <paramref name="scope"/> directly owns an active UI runtime.</summary>
    bool HasUi(InjectorScope scope);

    /// <summary>Attempts to capture all live UI surfaces and their resolved layout trees owned by <paramref name="scope"/>.</summary>
    bool TryCaptureUi(InjectorScope scope, out BridgeUiCapture capture);
}

/// <summary>Captured window canvas, pointer state, and ordered UI surface trees from one UI runtime.</summary>
/// <param name="CanvasWidth">Window framebuffer width in physical pixels.</param>
/// <param name="CanvasHeight">Window framebuffer height in physical pixels.</param>
/// <param name="MousePosition">Current pointer position in physical window pixels, when available.</param>
/// <param name="Surfaces">Active UI surfaces ordered by ascending draw order.</param>
public readonly record struct BridgeUiCapture(
    int CanvasWidth,
    int CanvasHeight,
    Vec2? MousePosition,
    BridgeUiSurfaceCapture[] Surfaces);

/// <summary>Captured viewport, scale, owning arena metadata, and traversed nodes for one UI surface.</summary>
/// <param name="Name">Human-readable surface name.</param>
/// <param name="Order">Draw and hit-test order value.</param>
/// <param name="Scale">Physical pixels per logical UI unit.</param>
/// <param name="Viewport">Physical pixel viewport rectangle.</param>
/// <param name="LogicalSize">Logical surface size in UI units.</param>
/// <param name="ArenaName">Display name of the underlying UI Ent arena.</param>
/// <param name="ArenaType">Full CLR name of the underlying UI Ent arena type.</param>
/// <param name="Nodes">Traversed UI nodes in exact back-to-front draw order.</param>
public readonly record struct BridgeUiSurfaceCapture(
    string Name,
    float Order,
    float Scale,
    Box2 Viewport,
    Vec2 LogicalSize,
    string ArenaName,
    string ArenaType,
    BridgeUiNodeCapture[] Nodes);

/// <summary>Captured layout geometry, visual summary, and interaction flags for one live UI Ent.</summary>
/// <param name="Ent">Live UI Ent handle.</param>
/// <param name="Parent">Parent UI Ent handle, or null for the surface root.</param>
/// <param name="Depth">Zero-based tree depth under the surface root.</param>
/// <param name="DrawOrder">Zero-based back-to-front draw index within the surface.</param>
/// <param name="Label">Human-readable short node label.</param>
/// <param name="Kind">Semantic node role such as Root, Button, Text, Image, Custom, Panel, Container, or Box.</param>
/// <param name="Text">Resolved text content when present.</param>
/// <param name="Rect">Resolved logical bounds within the surface.</param>
/// <param name="ScreenRect">Resolved physical pixel bounds on the host canvas.</param>
/// <param name="Padding">Resolved logical padding (left, top, right, bottom).</param>
/// <param name="Margin">Resolved logical margin (left, top, right, bottom).</param>
/// <param name="Color">Resolved background RGBA fill color.</param>
/// <param name="Layout">Inner child layout direction name, if non-default.</param>
/// <param name="Alignment">Alignment flags string, if set.</param>
/// <param name="States">Active state tags such as hovered, focused, pressed, selected, floating, interactive, or disabled.</param>
/// <param name="ChildCount">Number of active child nodes rendered under this node.</param>
/// <param name="UiKey">Optional semantic UI key assigned to this node for stable lookup and auditing.</param>
public readonly record struct BridgeUiNodeCapture(
    Ent Ent,
    Ent? Parent,
    int Depth,
    int DrawOrder,
    string Label,
    string Kind,
    string? Text,
    Box2 Rect,
    Box2 ScreenRect,
    Vec4 Padding,
    Vec4 Margin,
    Vec4 Color,
    string? Layout,
    string? Alignment,
    string[] States,
    int ChildCount,
    string? UiKey);
