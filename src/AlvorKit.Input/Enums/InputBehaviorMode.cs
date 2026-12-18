namespace AlvorKit;

/// <summary>Activation behavior for a digital input action.</summary>
public enum InputBehaviorMode
{
    /// <summary>Active while any bound input is held.</summary>
    Hold = 0,

    /// <summary>Flips active state on each press edge.</summary>
    Toggle = 1
}
