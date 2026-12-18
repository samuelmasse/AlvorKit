namespace AlvorKit;

/// <summary>Per-action retained runtime state for a <see cref="Vector2Action"/>.</summary>
internal struct Vector2ActionState
{
    public Vec2 Value;
    public Vec2 RawValue;
    public Vec2i DigitalStep;
    public Vec2i LastSocd;
    public Vec2i HeldStep;
    public double RepeatTimerX;
    public double RepeatTimerY;

    internal void ClearOutput()
    {
        Value = Vec2.Zero;
        RawValue = Vec2.Zero;
        DigitalStep = Vec2i.Zero;
        HeldStep = Vec2i.Zero;
        RepeatTimerX = 0;
        RepeatTimerY = 0;
    }
}
