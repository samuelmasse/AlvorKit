namespace AlvorKit;

/// <summary>Compact per-node snapshot passed across audit rules during one UI tree traversal.</summary>
/// <param name="ent">Live audited UI Ent handle.</param>
/// <param name="depth">Zero-based tree depth under the owning surface root.</param>
/// <param name="path">Slash-delimited hierarchy path from the owning surface root.</param>
/// <param name="uiKey">Optional semantic UI key assigned to this node.</param>
/// <param name="rect">Resolved logical bounds within the surface.</param>
/// <param name="screenRect">Resolved physical canvas bounds.</param>
/// <param name="floating">Whether this node is floating.</param>
/// <param name="scrollable">Whether this node is scrollable.</param>
/// <param name="noScrollOverflow">Whether this scrollable node must fit its content without requiring scrolling.</param>
internal readonly struct BridgeEngineUiAuditNode(
    Ent ent,
    int depth,
    string path,
    string? uiKey,
    Box2 rect,
    Box2 screenRect,
    bool floating,
    bool scrollable,
    bool noScrollOverflow)
{
    /// <summary>Gets the audited UI Ent handle.</summary>
    internal Ent Ent => ent;

    /// <summary>Gets the zero-based tree depth under the surface root.</summary>
    internal int Depth => depth;

    /// <summary>Gets the slash-delimited hierarchy path from the surface root.</summary>
    internal string Path => path;

    /// <summary>Gets the optional semantic UI key on this node.</summary>
    internal string? UiKey => uiKey;

    /// <summary>Gets the resolved logical bounds of this node.</summary>
    internal Box2 Rect => rect;

    /// <summary>Gets the resolved physical canvas bounds of this node.</summary>
    internal Box2 ScreenRect => screenRect;

    /// <summary>Gets whether this node is floating.</summary>
    internal bool Floating => floating;

    /// <summary>Gets whether this node is scrollable.</summary>
    internal bool Scrollable => scrollable;

    /// <summary>Gets whether this scrollable node must fit its content without overflowing.</summary>
    internal bool NoScrollOverflow => noScrollOverflow;

    /// <summary>Reads the internal UI node identifier lazily when emitting a diagnostic.</summary>
    internal long ReadEntId() => new BridgeEngineUiIdVisitor().Read(ent);
}
