namespace AlvorKit;

/// <summary>Behavior and initial visibility flags for <see cref="BlendWindowFrame"/>.</summary>
[Flags]
public enum BlendWindowFlags
{
    /// <summary>Starts closed with no title drag, close button, pin toggle, or parent clamping.</summary>
    None = 0,
    /// <summary>Window starts open when created.</summary>
    StartOpen = 0b0000_0001,
    /// <summary>Window can be repositioned by dragging its title bar.</summary>
    Draggable = 0b0000_0010,
    /// <summary>Displays a close button in the title bar.</summary>
    Closable = 0b0000_0100,
    /// <summary>Displays a pin toggle button in the title bar.</summary>
    Pinnable = 0b0000_1000,
    /// <summary>Window starts pinned when created.</summary>
    StartPinned = 0b0001_0000,
    /// <summary>Clamps window movement inside its parent layer bounds.</summary>
    ClampToParent = 0b0010_0000,
    /// <summary>Default interactive window behavior: open, draggable, closable, and clamped to parent.</summary>
    Default = StartOpen | Draggable | Closable | ClampToParent,
}
