namespace AlvorKit;

/// <summary>One styled text run, inline image, or line break supplied to <see cref="UiRichTextHandle"/>.</summary>
/// <param name="Kind">Segment content kind.</param>
/// <param name="Text">Source text string for <see cref="UiRichTextSegmentKind.Text"/> segments.</param>
/// <param name="Style">Per-segment typography, color, hover, and underline overrides.</param>
/// <param name="LinkKey">Optional link identifier; non-null segments become clickable with hover feedback.</param>
/// <param name="Image">Inline texture for <see cref="UiRichTextSegmentKind.Image"/> segments.</param>
/// <param name="ImageSize">Display size in logical UI units (zero falls back to texture pixel dimensions).</param>
/// <param name="ImageSubPosition">Top-left source texel origin within <paramref name="Image"/>.</param>
/// <param name="ImageSubSize">Source texel dimensions within <paramref name="Image"/> (zero uses full texture).</param>
public readonly record struct UiRichTextSegment(
    UiRichTextSegmentKind Kind,
    string Text,
    UiRichTextStyle Style,
    string? LinkKey,
    Texture? Image,
    Vec2 ImageSize,
    Vec2 ImageSubPosition,
    Vec2 ImageSubSize)
{
    /// <summary>Creates a plain text segment inheriting the block's default font and color.</summary>
    public static UiRichTextSegment Plain(string text) =>
        new(UiRichTextSegmentKind.Text, text, UiRichTextStyle.Default, null, null, Vec2.Zero, Vec2.Zero, Vec2.Zero);

    /// <summary>Creates a styled text segment with explicit typography or color overrides.</summary>
    public static UiRichTextSegment Styled(string text, UiRichTextStyle style) =>
        new(UiRichTextSegmentKind.Text, text, style, null, null, Vec2.Zero, Vec2.Zero, Vec2.Zero);

    /// <summary>Creates a clickable link segment with default link styling.</summary>
    public static UiRichTextSegment Link(string text, string linkKey) =>
        Link(text, linkKey, UiRichTextStyle.Default with { Underline = true });

    /// <summary>Creates a clickable link segment with explicit style overrides.</summary>
    public static UiRichTextSegment Link(string text, string linkKey, UiRichTextStyle style) =>
        new(UiRichTextSegmentKind.Text, text, style, linkKey, null, Vec2.Zero, Vec2.Zero, Vec2.Zero);

    /// <summary>Creates an inline image segment displaying the full <paramref name="texture"/> at <paramref name="size"/>.</summary>
    public static UiRichTextSegment InlineImage(Texture texture, Vec2 size) =>
        new(UiRichTextSegmentKind.Image, "", UiRichTextStyle.Default, null, texture, size, Vec2.Zero, Vec2.Zero);

    /// <summary>Creates an inline image segment displaying a sub-rectangle of <paramref name="texture"/>.</summary>
    public static UiRichTextSegment InlineImage(Texture texture, Vec2 size, Vec2 subPosition, Vec2 subSize) =>
        new(UiRichTextSegmentKind.Image, "", UiRichTextStyle.Default, null, texture, size, subPosition, subSize);

    /// <summary>Creates an explicit line break segment.</summary>
    public static UiRichTextSegment Break() =>
        new(UiRichTextSegmentKind.LineBreak, "", UiRichTextStyle.Default, null, null, Vec2.Zero, Vec2.Zero, Vec2.Zero);
}
