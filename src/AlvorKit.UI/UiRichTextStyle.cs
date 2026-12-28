namespace AlvorKit;

/// <summary>Per-segment font, color, hover color, and underline overrides for <see cref="UiRichText"/>.</summary>
/// <param name="Font">Optional font override; null uses the rich-text block default font.</param>
/// <param name="FontSize">Optional logical pixel font size override; 0 or negative uses the block default size.</param>
/// <param name="Color">Optional idle tint override; null uses the block default color.</param>
/// <param name="HoverColor">Optional hovered link tint override; null uses the block default hover color.</param>
/// <param name="Underline">Whether to draw an underline rule beneath this segment.</param>
public readonly record struct UiRichTextStyle(
    Font? Font,
    int FontSize,
    Vec4? Color,
    Vec4? HoverColor,
    bool Underline)
{
    /// <summary>Gets an empty style inheriting every property from the owning <see cref="UiRichText"/> block.</summary>
    public static UiRichTextStyle Default => default;

    /// <summary>Creates a style overriding only the idle text color.</summary>
    public static UiRichTextStyle Colored(Vec4 color) => new(null, 0, color, null, false);

    /// <summary>Creates a style for clickable links with explicit idle color, hover color, and underline flag.</summary>
    public static UiRichTextStyle Linked(Vec4 color, Vec4 hoverColor, bool underline) =>
        new(null, 0, color, hoverColor, underline);

    /// <summary>Creates a style overriding the font face and logical pixel size.</summary>
    public static UiRichTextStyle WithFont(Font font, int fontSize) => new(font, fontSize, null, null, false);
}
