namespace AlvorKit;

/// <summary>Side-agnostic and side-specific keyboard modifier flags for input bindings.</summary>
[Flags]
public enum InputModifierMask
{
    /// <summary>No modifiers required.</summary>
    None = 0,

    /// <summary>Either Shift key.</summary>
    Shift = 1 << 0,

    /// <summary>Either Control key.</summary>
    Control = 1 << 1,

    /// <summary>Either Alt key.</summary>
    Alt = 1 << 2,

    /// <summary>Either Super (Windows / Command) key.</summary>
    Super = 1 << 3,

    /// <summary>Specifically Left Shift.</summary>
    LeftShift = 1 << 4,

    /// <summary>Specifically Right Shift.</summary>
    RightShift = 1 << 5,

    /// <summary>Specifically Left Control.</summary>
    LeftControl = 1 << 6,

    /// <summary>Specifically Right Control.</summary>
    RightControl = 1 << 7,

    /// <summary>Specifically Left Alt.</summary>
    LeftAlt = 1 << 8,

    /// <summary>Specifically Right Alt.</summary>
    RightAlt = 1 << 9,

    /// <summary>Specifically Left Super.</summary>
    LeftSuper = 1 << 10,

    /// <summary>Specifically Right Super.</summary>
    RightSuper = 1 << 11
}
