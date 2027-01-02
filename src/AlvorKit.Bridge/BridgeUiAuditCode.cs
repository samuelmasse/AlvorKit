namespace AlvorKit;

/// <summary>Stable machine-readable diagnostic codes produced by <see cref="IBridgeUiAuditor"/>.</summary>
public static class BridgeUiAuditCode
{
    /// <summary>Visible non-floating child rect extends beyond a non-scrollable parent rect (&gt;1.5px error, &gt;0.75px warning).</summary>
    public const string ParentOverflow = "UI_PARENT_OVERFLOW";

    /// <summary>Visible single-line text width exceeds available horizontal space by more than 1.5 logical px.</summary>
    public const string TextClippedX = "UI_TEXT_CLIPPED_X";

    /// <summary>Visible text line height exceeds available vertical space by more than 2.0 logical px.</summary>
    public const string TextClippedY = "UI_TEXT_CLIPPED_Y";

    /// <summary>One or more runes in rendered text resolve to a missing or <c>.notdef</c> glyph.</summary>
    public const string MissingGlyph = "UI_MISSING_GLYPH";

    /// <summary>Two visible floating sibling plaques intersect by more than 1 screen px in both axes.</summary>
    public const string FloatingCollision = "UI_FLOATING_COLLISION";

    /// <summary>Visible drawable node resolves to a degenerate width or height of at most 0.5 logical px.</summary>
    public const string ZeroSizeDrawable = "UI_ZERO_SIZE_DRAWABLE";

    /// <summary>Visible list child combines positive relative and positive fixed size along its parent list axis.</summary>
    public const string RelativePlusFixed = "UI_RELATIVE_PLUS_FIXED";

    /// <summary>Enabled keyboard-focusable node sits completely outside the surface viewport outside any scroll view.</summary>
    public const string OffscreenFocusable = "UI_OFFSCREEN_FOCUSABLE";

    /// <summary>Child content overflows a scrollable container marked or audited to fit without scrolling.</summary>
    public const string UnexpectedScroll = "UI_UNEXPECTED_SCROLL";
}
