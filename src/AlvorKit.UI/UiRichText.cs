namespace AlvorKit;

/// <summary>Builds cached word-wrapped rich text nodes supporting inline images and clickable links with hover feedback.</summary>
public class UiRichText(SpriteBatchWriter sprites, UiScale scale, UiMouse uiMouse)
{
    private static readonly Vec4 DefaultHoverAccent = (0.95f, 0.78f, 0.38f, 1f);

    /// <summary>Creates a rich text builder bound to <paramref name="ui"/>.</summary>
    public UiRichText(UiRuntime ui) : this(ui.Sprites, ui.Scale, ui.Mouse) { }

    /// <summary>Mounts a rich text node on <paramref name="parent"/> with a default hover tint for links.</summary>
    public UiRichTextHandle Create(
        EntMut parent,
        Font defaultFont,
        int defaultFontSize,
        Vec4 defaultColor,
        TextLineAlignment alignment,
        Action<string>? onLinkClick) =>
        Create(parent, defaultFont, defaultFontSize, defaultColor, DefaultHoverAccent, alignment, onLinkClick);

    /// <summary>Mounts a rich text node on <paramref name="parent"/> with explicit default and hovered link colors.</summary>
    public UiRichTextHandle Create(
        EntMut parent,
        Font defaultFont,
        int defaultFontSize,
        Vec4 defaultColor,
        Vec4 defaultHoverColor,
        TextLineAlignment alignment,
        Action<string>? onLinkClick)
    {
        var layout = new UiRichTextLayout(defaultFont, defaultFontSize, defaultColor, defaultHoverColor, alignment);
        Node(parent, out var node);
        var handle = new UiRichTextHandle(node, sprites, scale, uiMouse, layout, onLinkClick);

        node.Mutate()
            .SizeRelativeV((1, 0))
            .SizeF(() => (0, handle.MeasureHeight(node.SizeR.X)))
            .IsSelectableV(true)
            .CursorF(() => handle.HoveredLink != null ? CursorShape.Hand : CursorShape.Default)
            .OnUpdateF(() => handle.UpdateHover(node))
            .OnClickF(handle.TriggerClick)
            .OnDrawF(() => handle.Draw(node));

        return handle;
    }
}
