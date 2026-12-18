namespace AlvorKit;

/// <summary>Zero-allocation handle for querying a registered digital input action.</summary>
public readonly struct DigitalAction
{
    private readonly InputActions owner;
    private readonly int index;

    /// <summary>Creates a handle bound to an action slot inside <paramref name="owner"/>.</summary>
    internal DigitalAction(InputActions owner, int index)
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

    /// <summary>Gets whether the action is currently active (respecting Hold or Toggle behavior).</summary>
    public bool IsDown => owner.ReadDigital(index).IsDown;

    /// <summary>Gets whether the action became active on the current tick.</summary>
    public bool WasPressed => owner.ReadDigital(index).WasPressed;

    /// <summary>Gets whether the action became inactive on the current tick.</summary>
    public bool WasReleased => owner.ReadDigital(index).WasReleased;

    /// <summary>Gets whether the action pressed or triggered a repeat tick (keyboard or synthesized gamepad repeat).</summary>
    public bool WasRepeated => owner.ReadDigital(index).WasRepeated;

    /// <summary>Gets the continuous pressure value in 0..1 (analog trigger/stick value or 0/1 for buttons).</summary>
    public float Value => owner.ReadDigital(index).Value;

    /// <summary>Gets how long in seconds the physical binding has been continuously held.</summary>
    public double HoldDuration => owner.ReadDigital(index).HoldDuration;

    /// <summary>Gets whether the binding was released within <see cref="InputActionOptions.TapMaxSeconds"/>.</summary>
    public bool WasTapped => owner.ReadDigital(index).WasTapped;

    /// <summary>Gets whether the binding has been held for at least <see cref="InputActionOptions.HoldMinSeconds"/>.</summary>
    public bool IsHeldLong => owner.ReadDigital(index).IsHeldLong;

    /// <summary>Gets whether the binding crossed <see cref="InputActionOptions.HoldMinSeconds"/> on this tick.</summary>
    public bool WasHeldLong => owner.ReadDigital(index).WasHeldLong;

    /// <summary>Gets whether a second press occurred within <see cref="InputActionOptions.DoubleTapWindowSeconds"/>.</summary>
    public bool WasDoubleTapped => owner.ReadDigital(index).WasDoubleTapped;

    /// <summary>Clears current-tick edge triggers on this action so downstream callers see it as already handled.</summary>
    public void Consume() => owner.ConsumeAction(index);

    /// <summary>Suppresses this action until all currently held physical bindings for it are released.</summary>
    public void SuppressUntilRelease() => owner.SuppressUntilRelease(index);

    /// <summary>Resets a Toggle-mode action back to inactive.</summary>
    public void ResetToggle() => owner.ResetToggle(index);
}
