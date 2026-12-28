namespace AlvorKit;

/// <summary>Identifies the content category of one <see cref="UiRichTextSegment"/>.</summary>
public enum UiRichTextSegmentKind
{
    /// <summary>Styled text run that participates in word wrapping and optional link hit-testing.</summary>
    Text,
    /// <summary>Inline texture quad laid out along the current line.</summary>
    Image,
    /// <summary>Explicit line break starting a new line.</summary>
    LineBreak,
}
