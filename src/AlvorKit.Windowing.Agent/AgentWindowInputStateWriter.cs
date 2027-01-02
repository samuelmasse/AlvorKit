namespace AlvorKit;

/// <summary>Formats deterministic input state for the agent command line.</summary>
internal static class AgentWindowInputStateWriter
{
    /// <summary>Writes one stable input-state line to the supplied output.</summary>
    /// <param name="output">Output stream receiving the diagnostic line.</param>
    /// <param name="focus">Current focus state reported by the host.</param>
    /// <param name="mouse">Current simulated mouse position.</param>
    /// <param name="input">Tracked input values.</param>
    internal static void Write(TextWriter output, bool focus, Vec2 mouse, AgentWindowInputState input)
    {
        var baseLine = string.Format(
            CultureInfo.InvariantCulture,
            "input focus={0} mouse=<{1:0.###} {2:0.###}> keys=[{3}] buttons=[{4}] text=\"{5}\"",
            focus.ToString().ToLowerInvariant(),
            mouse.X,
            mouse.Y,
            string.Join(", ", input.HeldKeys),
            string.Join(", ", input.HeldMouseButtons.Select(MouseButtonName)),
            Escape(input.PendingText));

        if (!input.HasConnectedGamepads)
        {
            output.WriteLine(baseLine);
            return;
        }

        output.WriteLine($"{baseLine} gamepads=[{FormatGamepads(input)}]");
    }

    private static string FormatGamepads(AgentWindowInputState input)
    {
        var parts = new List<string>();

        for (var i = 0; i < Gamepads.MaxSlots; i++)
        {
            if (input.TryGetGamepad(i, out var state))
                parts.Add($"{i}:{FormatGamepadButtons(state.Buttons)}");
        }

        return string.Join(", ", parts);
    }

    private static string FormatGamepadButtons(GamepadButtons buttons)
    {
        if (buttons == GamepadButtons.None)
            return "None";

        var names = new List<string>();
        AddIf(names, buttons, GamepadButtons.A, "A");
        AddIf(names, buttons, GamepadButtons.B, "B");
        AddIf(names, buttons, GamepadButtons.X, "X");
        AddIf(names, buttons, GamepadButtons.Y, "Y");
        AddIf(names, buttons, GamepadButtons.LeftBumper, "LeftBumper");
        AddIf(names, buttons, GamepadButtons.RightBumper, "RightBumper");
        AddIf(names, buttons, GamepadButtons.Back, "Back");
        AddIf(names, buttons, GamepadButtons.Start, "Start");
        AddIf(names, buttons, GamepadButtons.Guide, "Guide");
        AddIf(names, buttons, GamepadButtons.LeftThumb, "LeftThumb");
        AddIf(names, buttons, GamepadButtons.RightThumb, "RightThumb");
        AddIf(names, buttons, GamepadButtons.DPadUp, "DPadUp");
        AddIf(names, buttons, GamepadButtons.DPadRight, "DPadRight");
        AddIf(names, buttons, GamepadButtons.DPadDown, "DPadDown");
        AddIf(names, buttons, GamepadButtons.DPadLeft, "DPadLeft");
        return string.Join("|", names);
    }

    private static void AddIf(List<string> names, GamepadButtons all, GamepadButtons flag, string label)
    {
        if ((all & flag) != 0)
            names.Add(label);
    }

    /// <summary>Formats a mouse button using friendly Left/Right/Middle names when applicable.</summary>
    internal static string MouseButtonName(MouseButton button) => button switch
    {
        MouseButton.Left => nameof(MouseButton.Left),
        MouseButton.Right => nameof(MouseButton.Right),
        MouseButton.Middle => nameof(MouseButton.Middle),
        _ => button.ToString()
    };

    private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}
