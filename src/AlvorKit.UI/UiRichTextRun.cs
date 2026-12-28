namespace AlvorKit;

/// <summary>One laid-out text run or inline image produced by <see cref="UiRichTextLayout"/>.</summary>
internal readonly record struct UiRichTextRun(
    int SegmentIndex,
    int TextStart,
    int TextLength,
    Vec2 Offset,
    Vec2 Size,
    bool IsImage);
