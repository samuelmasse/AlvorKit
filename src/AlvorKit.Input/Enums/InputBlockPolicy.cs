namespace AlvorKit;

/// <summary>Controls which hardware inputs an active context blocks from reaching lower-priority contexts.</summary>
[Flags]
public enum InputBlockPolicy
{
    /// <summary>Only physical inputs matched by bindings in this context are consumed.</summary>
    PassThrough = 0,

    /// <summary>Blocks all keyboard inputs from lower-priority contexts.</summary>
    BlockKeyboard = 1 << 0,

    /// <summary>Blocks all mouse inputs from lower-priority contexts.</summary>
    BlockMouse = 1 << 1,

    /// <summary>Blocks all gamepad and raw joystick inputs from lower-priority contexts.</summary>
    BlockGamepad = 1 << 2,

    /// <summary>Blocks keyboard, mouse, and gamepad inputs from lower-priority contexts.</summary>
    BlockAll = BlockKeyboard | BlockMouse | BlockGamepad
}
