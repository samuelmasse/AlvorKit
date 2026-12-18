namespace AlvorKit;

/// <summary>Keyboard modifier flags reported by windowing input.</summary>
[Flags]
public enum KeyModifiers
{
    /// <summary>No modifiers are active.</summary>
    None = 0,

    /// <summary>Either Shift key is held.</summary>
    Shift = 1 << 0,

    /// <summary>Either Control key is held.</summary>
    Control = 1 << 1,

    /// <summary>Either Alt key is held.</summary>
    Alt = 1 << 2,

    /// <summary>Either Super (Windows / Command) key is held.</summary>
    Super = 1 << 3,

    /// <summary>Caps Lock is toggled on.</summary>
    CapsLock = 1 << 4,

    /// <summary>Num Lock is toggled on.</summary>
    NumLock = 1 << 5
}
