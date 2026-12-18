namespace AlvorKit;

/// <summary>Zero-allocation handle for querying a registered 1D scalar input action.</summary>
public readonly struct AxisAction
{
    private readonly InputActions owner;
    private readonly int index;

    /// <summary>Creates a handle bound to an action slot inside <paramref name="owner"/>.</summary>
    internal AxisAction(InputActions owner, int index)
    {
        this.owner = owner;
        this.index = index;
    }

    /// <summary>Gets whether this handle refers to a registered action.</summary>
    public bool IsValid => owner != null;

    /// <summary>Gets the action identifier.</summary>
    public InputActionId Id => owner.GetDefinition(index).Id;

    /// <summary>Gets the action definition metadata and active bindings.</summary>
    public InputActionDefinition Definition => owner.GetDefinition(index);

    /// <summary>Gets the processed axis value (clamped to -1..+1 for directional axes, or signed delta for wheel/mouse).</summary>
    public float Value => owner.ReadAxis(index).Value;

    /// <summary>Gets the unprocessed signed value before sensitivity and inversion.</summary>
    public float RawValue => owner.ReadAxis(index).RawValue;

    /// <summary>Gets the frame-to-frame change in <see cref="Value"/>.</summary>
    public float Delta => owner.ReadAxis(index).Delta;

    /// <summary>Gets discrete stepped direction (-1, 0, or +1) with press and repeat cadence.</summary>
    public int DigitalStep => owner.ReadAxis(index).DigitalStep;

    /// <summary>Gets whether the current frame's value came from a delta/impulse input such as the mouse wheel.</summary>
    public bool IsDeltaInput => owner.ReadAxis(index).IsDeltaInput;

    /// <summary>Attaches plain-English Negative/Positive direction labels (for example <c>up</c>/<c>down</c>) for config docs.</summary>
    public AxisAction WithLabels(string negativeLabel, string positiveLabel)
    {
        owner.GetDefinition(index).SetAxisLabels(negativeLabel, positiveLabel);
        return this;
    }

    /// <summary>Clears this action's current-tick values so downstream callers do not re-handle it.</summary>
    public void Consume() => owner.ConsumeAction(index);
}
