namespace AlvorKit;

/// <summary>Per-action retained runtime state for a <see cref="DigitalAction"/>.</summary>
internal struct DigitalActionState
{
    public bool IsDown;
    public bool WasPressed;
    public bool WasReleased;
    public bool WasRepeated;
    public bool WasTapped;
    public bool IsHeldLong;
    public bool WasHeldLong;
    public bool WasDoubleTapped;
    public bool PhysicalDown;
    public bool ToggleActive;
    public bool SuppressedUntilRelease;
    public bool WaitingForRelease;
    public bool LongHoldFired;
    public float Value;
    public double HoldDuration;
    public double RepeatTimer;
    public double TimeSinceLastTap;
    public bool HasPendingTap;

    internal void ClearEdges()
    {
        WasPressed = false;
        WasReleased = false;
        WasRepeated = false;
        WasTapped = false;
        WasHeldLong = false;
        WasDoubleTapped = false;
    }

    internal void ClearOutput()
    {
        IsDown = false;
        Value = 0f;
        IsHeldLong = false;
        PhysicalDown = false;
        SuppressedUntilRelease = false;
        WaitingForRelease = false;
        LongHoldFired = false;
        HoldDuration = 0;
        RepeatTimer = 0;
        TimeSinceLastTap = 0;
        HasPendingTap = false;
        ClearEdges();
    }
}
