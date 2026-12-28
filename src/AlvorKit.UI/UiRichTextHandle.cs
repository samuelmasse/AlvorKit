namespace AlvorKit;

/// <summary>Mutable segment content, cached layout height, and hovered link state for a <see cref="UiRichText"/> node.</summary>
public class UiRichTextHandle
{
    private readonly EntMut root;
    private readonly SpriteBatchWriter sprites;
    private readonly UiScale scale;
    private readonly UiMouse uiMouse;
    private readonly UiRichTextLayout layout;
    private readonly Action<string>? onLinkClick;
    private UiRichTextSegment[] segments = [];
    private HandleState state;

    /// <summary>Gets the mounted UI node displaying this rich text block.</summary>
    public EntMut Root => root;

    /// <summary>Gets the cached total content height in logical UI units for the latest measured width.</summary>
    public float ContentHeight => layout.ContentHeight;

    /// <summary>Gets the currently hovered link key, or null when the cursor is not over a link.</summary>
    public string? HoveredLink => state.HoveredLink;

    /// <summary>Gets the monotonic content revision incremented on <see cref="SetSegments"/> and <see cref="Clear"/>.</summary>
    public int Revision => state.Revision;

    internal UiRichTextHandle(
        EntMut root,
        SpriteBatchWriter sprites,
        UiScale scale,
        UiMouse uiMouse,
        UiRichTextLayout layout,
        Action<string>? onLinkClick)
    {
        this.root = root;
        this.sprites = sprites;
        this.scale = scale;
        this.uiMouse = uiMouse;
        this.layout = layout;
        this.onLinkClick = onLinkClick;
    }

    /// <summary>Replaces the rich text content with <paramref name="nextSegments"/> and invalidates the layout cache.</summary>
    public void SetSegments(ReadOnlySpan<UiRichTextSegment> nextSegments)
    {
        segments = [.. nextSegments];
        state.Revision++;
        state.HoveredLink = null;
    }

    /// <summary>Clears all rich text segments and invalidates the layout cache.</summary>
    public void Clear()
    {
        segments = [];
        state.Revision++;
        state.HoveredLink = null;
    }

    /// <summary>Updates the layout cache for <paramref name="availableWidth"/> and returns <see cref="ContentHeight"/>.</summary>
    public float MeasureHeight(float availableWidth)
    {
        layout.EnsureLayout(sprites, segments, state.Revision, availableWidth, scale.Scale);
        return layout.ContentHeight;
    }

    internal void UpdateHover(EntMut node)
    {
        layout.EnsureLayout(sprites, segments, state.Revision, node.SizeR.X, scale.Scale);
        state.HoveredLink = node.IsHoveredR ? layout.HitTestLink(uiMouse.Position - node.PositionR) : null;
    }

    internal void TriggerClick()
    {
        if (state.HoveredLink != null)
            onLinkClick?.Invoke(state.HoveredLink);
    }

    internal void Draw(EntMut node)
    {
        layout.EnsureLayout(sprites, segments, state.Revision, node.SizeR.X, scale.Scale);
        layout.Draw(sprites, segments, node.PositionR, scale.Scale, state.HoveredLink);
    }

    private struct HandleState
    {
        public int Revision;
        public string? HoveredLink;
    }
}
