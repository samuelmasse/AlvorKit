namespace AlvorKit;

/// <summary>Imperative state and node handles for one floating window built by <see cref="BlendWindowFrame"/>.</summary>
public class BlendWindowHandle
{
    private const byte OpenBit = 0b01;
    private const byte PinnedBit = 0b10;

    private readonly EntMut root;
    private readonly EntMut header;
    private readonly EntMut body;
    private readonly BlendWindowDeck? deck;
    private readonly Box2 sizeBounds;
    private Box2 rect;
    private float order;
    private byte stateFlags;

    /// <summary>Gets the floating window root node.</summary>
    public EntMut Root => root;

    /// <summary>Gets the window title bar header node.</summary>
    public EntMut Header => header;

    /// <summary>Gets the window content body node where callers mount child controls.</summary>
    public EntMut Body => body;

    /// <summary>Gets the current top-left window position in logical UI units.</summary>
    public Vec2 Position => rect.Min;

    /// <summary>Gets the current window size in logical UI units.</summary>
    public Vec2 Size => rect.Size;

    /// <summary>Gets the minimum allowed window dimensions.</summary>
    public Vec2 MinSize => sizeBounds.Min;

    /// <summary>Gets the maximum allowed window dimensions.</summary>
    public Vec2 MaxSize => sizeBounds.Max;

    /// <summary>Gets the current z-order value assigned by the window's <see cref="BlendWindowDeck"/>.</summary>
    public float Order => order;

    /// <summary>Gets whether the window is currently open and enabled.</summary>
    public bool IsOpen => (stateFlags & OpenBit) != 0;

    /// <summary>Gets or sets whether the window is pinned (for HUD persistence across modal toggles).</summary>
    public bool IsPinned
    {
        get => (stateFlags & PinnedBit) != 0;
        set => stateFlags = value ? (byte)(stateFlags | PinnedBit) : (byte)(stateFlags & ~PinnedBit);
    }

    internal BlendWindowHandle(EntMut root, EntMut header, EntMut body, BlendWindowOptions options)
    {
        this.root = root;
        this.header = header;
        this.body = body;
        deck = options.Deck;
        sizeBounds = new(options.MinSize, options.MaxSize);
        var clampedSize = ClampSize(options.InitialSize);
        rect = new(options.InitialPosition, options.InitialPosition + clampedSize);
        order = deck != null ? deck.NextOrder() : 0f;

        if ((options.Flags & BlendWindowFlags.StartOpen) != 0)
            stateFlags |= OpenBit;

        if ((options.Flags & BlendWindowFlags.StartPinned) != 0)
            stateFlags |= PinnedBit;
    }

    /// <summary>Promotes this window to the front of its <see cref="BlendWindowDeck"/>.</summary>
    public void Focus()
    {
        if (deck != null)
            order = deck.NextOrder();
    }

    /// <summary>Opens this window and raises it to the front of its deck.</summary>
    public void Open()
    {
        stateFlags |= OpenBit;
        Focus();
    }

    /// <summary>Hides this window without destroying its node subtree.</summary>
    public void Close() => stateFlags = (byte)(stateFlags & ~OpenBit);

    /// <summary>Moves the window's top-left corner to <paramref name="position"/>.</summary>
    public void Move(Vec2 position) => rect = new(position, position + rect.Size);

    /// <summary>Resizes the window to <paramref name="size"/> clamped within <see cref="MinSize"/> and <see cref="MaxSize"/>.</summary>
    public void Resize(Vec2 size)
    {
        var clamped = ClampSize(size);
        rect = new(rect.Min, rect.Min + clamped);
    }

    /// <summary>Updates both position and clamped size atomically (used by left/top edge resize handles).</summary>
    public void SetBounds(Vec2 position, Vec2 size)
    {
        var clamped = ClampSize(size);
        rect = new(position, position + clamped);
    }

    internal Vec2 ClampSize(Vec2 size) => new(
        Math.Clamp(size.X, sizeBounds.Min.X, sizeBounds.Max.X),
        Math.Clamp(size.Y, sizeBounds.Min.Y, sizeBounds.Max.Y));
}
