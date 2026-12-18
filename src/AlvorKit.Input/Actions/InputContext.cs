namespace AlvorKit;

/// <summary>Handle controlling activation and priority-stack participation of a named input context.</summary>
public class InputContext
{
    private readonly string name;
    private readonly int priority;
    private readonly InputBlockPolicy blockPolicy;
    private InputContext? gamepadGate;
    private int activeCount;
    private bool enabled;

    /// <summary>Gets the context name.</summary>
    public string Name => name;

    /// <summary>Gets the evaluation priority (higher values evaluate first).</summary>
    public int Priority => priority;

    /// <summary>Gets which hardware categories this context blocks from lower-priority contexts while active.</summary>
    public InputBlockPolicy BlockPolicy => blockPolicy;

    /// <summary>Gets the optional gate context that must be active for gamepad bindings in this context to evaluate.</summary>
    public InputContext? GamepadGate => gamepadGate;

    /// <summary>Gets whether this context is currently active (either enabled directly or via an active lease).</summary>
    public bool IsActive => enabled || activeCount > 0;

    /// <summary>Creates a named input context.</summary>
    internal InputContext(string name, int priority, InputBlockPolicy blockPolicy, bool initiallyEnabled)
    {
        this.name = name;
        this.priority = priority;
        this.blockPolicy = blockPolicy;
        enabled = initiallyEnabled;
    }

    /// <summary>Explicitly enables or disables this context.</summary>
    public void SetEnabled(bool value) => enabled = value;

    /// <summary>
    /// Requires <paramref name="gate"/> to be active before gamepad bindings in this context evaluate; keyboard and
    /// mouse bindings remain unaffected.
    /// </summary>
    public void SetGamepadGate(InputContext? gate) => gamepadGate = gate;

    /// <summary>Increments an activation lease count (pair with <see cref="PopLease"/> or <see cref="Acquire"/>).</summary>
    public void PushLease() => activeCount++;

    /// <summary>Decrements an activation lease count previously raised by <see cref="PushLease"/>.</summary>
    public void PopLease()
    {
        if (activeCount > 0)
            activeCount--;
    }

    /// <summary>Activates this context for the lifetime of the returned scope handle.</summary>
    public InputContextLease Acquire()
    {
        PushLease();
        return new(this);
    }
}
