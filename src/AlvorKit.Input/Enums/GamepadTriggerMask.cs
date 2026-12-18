namespace AlvorKit;

/// <summary>Gamepad analog trigger modifier flags that must be held simultaneously for a chorded input step.</summary>
[Flags]
public enum GamepadTriggerMask
{
    /// <summary>No trigger modifiers required.</summary>
    None = 0,

    /// <summary>Left trigger (LT / L2 / ZL).</summary>
    Left = 1 << 0,

    /// <summary>Right trigger (RT / R2 / ZR).</summary>
    Right = 1 << 1
}
