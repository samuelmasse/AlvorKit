namespace AlvorKit;

/// <summary>Visual theme controlling typography, colors, and spacing for the top-most UI tooltip surface.</summary>
/// <param name="TitleFont">Font used for the first (title) line of a tooltip.</param>
/// <param name="BodyFont">Font used for muted detail lines below the title.</param>
/// <param name="TitleFontSize">Logical font size for the title line.</param>
/// <param name="BodyFontSize">Logical font size for body detail lines.</param>
/// <param name="Background">Tooltip panel fill color.</param>
/// <param name="Border">Crisp 1-unit border color drawn around the tooltip panel.</param>
/// <param name="Shadow">Drop-shadow fill color drawn beneath the tooltip panel.</param>
/// <param name="TitleColor">Text color of the emphasized title line.</param>
/// <param name="BodyColor">Text color of muted detail lines.</param>
/// <param name="Padding">Inner panel padding as <c>(left, top, right, bottom)</c>.</param>
/// <param name="LineSpacing">Vertical spacing between consecutive lines.</param>
/// <param name="SwatchSize">Width and height of the optional color swatch beside the title.</param>
public readonly record struct UiTooltipTheme(
    Font TitleFont,
    Font BodyFont,
    int TitleFontSize,
    int BodyFontSize,
    Vec4 Background,
    Vec4 Border,
    Vec4 Shadow,
    Vec4 TitleColor,
    Vec4 BodyColor,
    Vec4 Padding,
    float LineSpacing,
    Vec2 SwatchSize)
{
    /// <summary>Gets the optional drop-shadow offset applied to the title line.</summary>
    public Vec2 TitleShadowOffset { get; init; }

    /// <summary>Gets the optional drop-shadow color applied to the title line.</summary>
    public Vec4 TitleShadowColor { get; init; }

    /// <summary>Creates the default dark slate tooltip theme using <paramref name="font"/>.</summary>
    public static UiTooltipTheme CreateSlate(Font font)
    {
        ArgumentNullException.ThrowIfNull(font);
        return new(
            font,
            font,
            11,
            10,
            new(0.06f, 0.08f, 0.11f, 0.96f),
            new(0.45f, 0.56f, 0.72f, 0.65f),
            new(0.00f, 0.00f, 0.00f, 0.42f),
            new(0.95f, 0.97f, 1.00f, 0.98f),
            new(0.74f, 0.82f, 0.92f, 0.92f),
            new(9f, 6f, 9f, 6f),
            2f,
            new(8f, 8f));
    }
}
