namespace AlvorKit;

/// <summary>Simultaneous opposing cardinal direction (SOCD) resolution strategy for digital axis composites.</summary>
public enum InputSocdMode
{
    /// <summary>Opposing negative and positive inputs cancel to 0.</summary>
    Cancel = 0,

    /// <summary>The most recently pressed direction overrides the older held direction.</summary>
    LastInputWins = 1,

    /// <summary>Positive direction wins when both are held.</summary>
    PreferPositive = 2,

    /// <summary>Negative direction wins when both are held.</summary>
    PreferNegative = 3
}
