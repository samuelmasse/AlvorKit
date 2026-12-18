namespace AlvorKit;

/// <summary>Defines which keyboard, mouse, and connected gamepad order feed one local player index.</summary>
/// <param name="AcceptKeyboardMouse">Whether this player accepts keyboard and mouse bindings.</param>
/// <param name="AcceptGamepad">Whether this player accepts gamepad and raw joystick bindings.</param>
/// <param name="GamepadSlot">Zero-based connected gamepad ordinal (0 = 1st connected pad), or -1 to follow any connected gamepad.</param>
public readonly record struct InputPlayerRouting(bool AcceptKeyboardMouse, bool AcceptGamepad, int GamepadSlot)
{
    /// <summary>Player index indicating a shared action usable by keyboard/mouse and any connected controller.</summary>
    public const int AnyPlayer = -1;

    /// <summary>Single-player default: keyboard, mouse, and any connected gamepad.</summary>
    public static InputPlayerRouting AnyDevice => new(true, true, -1);

    /// <summary>Keyboard and mouse only (ignores gamepads).</summary>
    public static InputPlayerRouting KeyboardMouseOnly => new(true, false, -1);

    /// <summary>Keyboard, mouse, and one dedicated connected gamepad ordinal (0 = 1st connected controller).</summary>
    public static InputPlayerRouting KeyboardAndGamepad(int slot) => new(true, true, ValidateSlot(slot));

    /// <summary>One dedicated connected gamepad ordinal only (0 = 1st connected controller, ignores keyboard and mouse).</summary>
    public static InputPlayerRouting GamepadOnly(int slot) => new(false, true, ValidateSlot(slot));

    /// <summary>Formats this routing into its canonical PascalCase <c>Controls.toml</c> value.</summary>
    public string FormatToken()
    {
        if (AcceptKeyboardMouse && !AcceptGamepad)
            return "KeyboardMouse";

        if (!AcceptKeyboardMouse && AcceptGamepad && GamepadSlot >= 0)
            return $"Gamepad{GamepadSlot + 1}";

        if (AcceptKeyboardMouse && AcceptGamepad && GamepadSlot >= 0)
            return $"KeyboardAndGamepad{GamepadSlot + 1}";

        return "AnyDevice";
    }

    /// <summary>Parses a PascalCase <c>Controls.toml</c> player routing token.</summary>
    public static bool TryParseToken(string text, out InputPlayerRouting routing)
    {
        routing = default;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();

        if (trimmed.Equals("AnyDevice", StringComparison.OrdinalIgnoreCase))
        {
            routing = AnyDevice;
            return true;
        }

        if (trimmed.Equals("KeyboardMouse", StringComparison.OrdinalIgnoreCase))
        {
            routing = KeyboardMouseOnly;
            return true;
        }

        if (trimmed.StartsWith("KeyboardAndGamepad", StringComparison.OrdinalIgnoreCase)
            && TryParseOneBasedSlot(trimmed[18..], out var kbPadSlot))
        {
            routing = KeyboardAndGamepad(kbPadSlot);
            return true;
        }

        if (trimmed.StartsWith("Gamepad", StringComparison.OrdinalIgnoreCase)
            && TryParseOneBasedSlot(trimmed[7..], out var padSlot))
        {
            routing = GamepadOnly(padSlot);
            return true;
        }

        return false;
    }

    private static bool TryParseOneBasedSlot(string digits, out int zeroBasedSlot)
    {
        if (int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var oneBased)
            && oneBased >= 1 && oneBased <= Gamepads.MaxSlots)
        {
            zeroBasedSlot = oneBased - 1;
            return true;
        }

        zeroBasedSlot = -1;
        return false;
    }

    private static int ValidateSlot(int slot)
    {
        if ((uint)slot >= Gamepads.MaxSlots)
            throw new ArgumentOutOfRangeException(nameof(slot), "Gamepad slot must be between 0 and 15.");

        return slot;
    }
}
