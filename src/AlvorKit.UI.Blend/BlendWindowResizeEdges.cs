namespace AlvorKit;

/// <summary>Flags identifying which edges and corners of a floating window can be resized interactively.</summary>
[Flags]
public enum BlendWindowResizeEdges
{
    /// <summary>Disables interactive edge and corner resizing.</summary>
    None = 0,
    /// <summary>Allows resizing by dragging the left edge.</summary>
    Left = 0b0001,
    /// <summary>Allows resizing by dragging the right edge.</summary>
    Right = 0b0010,
    /// <summary>Allows resizing by dragging the top edge.</summary>
    Top = 0b0100,
    /// <summary>Allows resizing by dragging the bottom edge.</summary>
    Bottom = 0b1000,
    /// <summary>Allows resizing from all four edges and all four corners.</summary>
    All = Left | Right | Top | Bottom,
}
