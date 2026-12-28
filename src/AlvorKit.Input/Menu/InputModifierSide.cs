namespace AlvorKit;

/// <summary>Selects whether a standalone modifier key binding matches either side, left only, or right only.</summary>
public enum InputModifierSide
{
    /// <summary>Matches either the left or right modifier key (for example <c>Ctrl</c>).</summary>
    Either = 0,

    /// <summary>Matches only the left modifier key (for example <c>Key.LeftControl</c>).</summary>
    Left = 1,

    /// <summary>Matches only the right modifier key (for example <c>Key.RightControl</c>).</summary>
    Right = 2
}
