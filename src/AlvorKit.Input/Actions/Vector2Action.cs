namespace AlvorKit;

/// <summary>Zero-allocation handle for querying a registered 2D vector input action.</summary>
public readonly struct Vector2Action
{
    private readonly InputActions owner;
    private readonly int index;

    /// <summary>Creates a handle bound to an action slot inside <paramref name="owner"/>.</summary>
    internal Vector2Action(InputActions owner, int index)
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

    /// <summary>Gets the processed 2D vector (normalized direction or scaled look delta).</summary>
    public Vec2 Value => owner.ReadVector2(index).Value;

    /// <summary>Gets the raw unprocessed 2D vector.</summary>
    public Vec2 RawValue => owner.ReadVector2(index).RawValue;

    /// <summary>Gets discrete stepped 2D direction (-1/0/+1 per axis) with press and repeat cadence.</summary>
    public Vec2i DigitalStep => owner.ReadVector2(index).DigitalStep;

    /// <summary>Gets the Euclidean magnitude of <see cref="Value"/>.</summary>
    public float Length => Value.Length;

    /// <summary>Clears this action's current-tick values so downstream callers do not re-handle it.</summary>
    public void Consume() => owner.ConsumeAction(index);
}
