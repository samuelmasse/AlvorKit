namespace AlvorKit;

/// <summary>User preference for controller button prompt glyphs.</summary>
public enum InputGlyphPreference
{
    /// <summary>Detect automatically from the active controller's name and GUID.</summary>
    Auto = 0,

    /// <summary>Force Xbox button glyphs.</summary>
    Xbox = 1,

    /// <summary>Force PlayStation button glyphs.</summary>
    PlayStation = 2,

    /// <summary>Force Nintendo button glyphs.</summary>
    Nintendo = 3,

    /// <summary>Force hardware-neutral generic labels.</summary>
    Generic = 4
}
