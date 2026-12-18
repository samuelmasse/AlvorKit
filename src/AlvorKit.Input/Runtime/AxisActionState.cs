namespace AlvorKit;

/// <summary>Per-action retained runtime state for an <see cref="AxisAction"/>.</summary>
internal struct AxisActionState
{
    public float Value;
    public float RawValue;
    public float PreviousValue;
    public float Delta;
    public int DigitalStep;
    public bool IsDeltaInput;
    public int LastSocdDirection;
    public int HeldStepDirection;
    public double RepeatTimer;

    internal void ClearOutput()
    {
        Value = 0f;
        RawValue = 0f;
        Delta = 0f;
        DigitalStep = 0;
        IsDeltaInput = false;
        HeldStepDirection = 0;
        RepeatTimer = 0;
    }
}
