namespace AlvorKit;

/// <summary>Coordinates monotonically increasing z-order values across floating windows on an ordered board layer.</summary>
public class BlendWindowDeck(float initialOrder)
{
    private float nextOrder = initialOrder;

    /// <summary>Gets the most recently allocated z-order value.</summary>
    public float CurrentOrder => nextOrder;

    /// <summary>Creates a window deck starting at z-order 1.</summary>
    public BlendWindowDeck() : this(1f) { }

    /// <summary>Allocates and returns the next strictly greater z-order value.</summary>
    public float NextOrder()
    {
        nextOrder += 1f;
        return nextOrder;
    }
}
