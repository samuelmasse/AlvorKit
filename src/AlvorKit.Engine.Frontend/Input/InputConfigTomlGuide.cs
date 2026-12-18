namespace AlvorKit;

/// <summary>Formats the player-facing header, players section, settings comments, and reference in <c>Controls.toml</c>.</summary>
internal static class InputConfigTomlGuide
{
    /// <summary>Appends the plain-English top header explaining how to edit and reset <c>Controls.toml</c>.</summary>
    internal static void AppendHeader(StringBuilder sb, bool isMultiplayer)
    {
        sb.AppendLine("# Controls configuration");
        sb.AppendLine("#");
        sb.AppendLine("# Edit this file with any text editor to customize your controls.");
        sb.AppendLine("# Save the file and restart the game to apply your changes.");
        sb.AppendLine("# Delete this file at any time to restore the default controls.");
        sb.AppendLine("#");
        sb.AppendLine("# Quick syntax:");
        sb.AppendLine("#   - Multiple inputs per action: Pause = [\"Key.Escape\", \"Pad.Start\"]");
        sb.AppendLine("#   - Unbind an action:           ToggleVSync = []");
        sb.AppendLine("#   - Key combinations use \"+\":   \"Ctrl+Key.S\", \"Shift+Key.Tab\", \"Pad.LB+Pad.A\"");
        sb.AppendLine("#   - Sequences use commas:       \"Ctrl+Key.K, Key.A\"");
        sb.AppendLine("#   - Physical keys use Key.* (same key position on AZERTY/QWERTZ keyboards).");
        sb.AppendLine("#     Printed keyboard letters use Char.* (for example \"Char.Z\").");

        if (isMultiplayer)
            sb.AppendLine("#   - Full reference (action shapes, player routing, all valid Key/Mouse/Pad names,");
        else sb.AppendLine("#   - Full reference (action shapes, all valid Key/Mouse/Pad names,");

        sb.AppendLine("#     and advanced options) is at the bottom of this file.");
    }

    /// <summary>Appends the <c>[Players]</c> routing section for local multiplayer games.</summary>
    internal static void AppendPlayers(StringBuilder sb, IReadOnlyList<InputPlayerRouting> players)
    {
        if (players.Count <= 1)
            return;

        sb.AppendLine();
        sb.AppendLine("# Player device assignment (controls which keyboard/controllers feed each player)");
        sb.AppendLine("# Values: \"AnyDevice\", \"KeyboardMouse\", \"Gamepad1\", \"Gamepad2\",");
        sb.AppendLine("#         \"KeyboardAndGamepad1\", \"KeyboardAndGamepad2\", ...");
        sb.AppendLine("[Players]");

        for (var i = 0; i < players.Count; i++)
            sb.Append("Player").Append(i + 1).Append(" = ").Append(Quote(players[i].FormatToken())).AppendLine();
    }

    /// <summary>Appends the commented <c>[Settings]</c> section in PascalCase.</summary>
    internal static void AppendSettings(StringBuilder sb, InputSettings settings)
    {
        sb.AppendLine();
        sb.AppendLine("# General input settings");
        sb.AppendLine("[Settings]");
        sb.AppendLine("# Controller button label style: \"Auto\", \"Xbox\", \"PlayStation\", \"Nintendo\", or \"Generic\"");
        sb.Append("GlyphStyle = ").Append(Quote(settings.Gamepad.GlyphPreference.ToString())).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Mouse look sensitivity [horizontal, vertical] (1 = default)");
        sb.Append("MouseSensitivity = ").Append(FormatVec2(settings.Mouse.Sensitivity)).AppendLine();
        sb.AppendLine("# Reverse horizontal or vertical mouse movement");
        sb.Append("MouseInvertX = ").Append(FormatBool(settings.Mouse.InvertX)).AppendLine();
        sb.Append("MouseInvertY = ").Append(FormatBool(settings.Mouse.InvertY)).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Controller stick sensitivity [horizontal, vertical] (1 = default)");
        sb.Append("GamepadSensitivity = ").Append(FormatVec2(settings.Gamepad.Sensitivity)).AppendLine();
        sb.AppendLine("# Reverse horizontal or vertical controller look movement");
        sb.Append("GamepadInvertX = ").Append(FormatBool(settings.Gamepad.InvertX)).AppendLine();
        sb.Append("GamepadInvertY = ").Append(FormatBool(settings.Gamepad.InvertY)).AppendLine();
        sb.AppendLine("# Stick deadzones [inner, outer] from 0 to 1 (ignores small stick drift near center)");
        sb.Append("LeftStickDeadzone = ").Append(FormatVec2(settings.Gamepad.LeftStickDeadzone)).AppendLine();
        sb.Append("RightStickDeadzone = ").Append(FormatVec2(settings.Gamepad.RightStickDeadzone)).AppendLine();
        sb.AppendLine("# Deadzone shape: \"Radial\" (circular) or \"Axial\" (separate X and Y)");
        sb.Append("DeadzoneMode = ").Append(Quote(settings.Gamepad.DeadzoneMode.ToString())).AppendLine();
        sb.AppendLine("# Trigger press and release thresholds [press, release] from 0 to 1");
        sb.Append("TriggerThreshold = ").Append(FormatVec2(settings.Gamepad.TriggerThreshold)).AppendLine();
        sb.AppendLine("# Stick look response curve (1 = linear, 2 = finer precision near center)");
        sb.Append("GamepadLookCurve = ").Append(FormatFloat(settings.Timing.GamepadLookCurve)).AppendLine();
        sb.AppendLine("# Maximum controller look turn speed in degrees per second");
        sb.Append("GamepadLookSpeed = ").Append(FormatFloat(settings.Timing.GamepadLookSpeed)).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Menu key-hold repeat delay and repeat speed, in seconds");
        sb.Append("RepeatDelay = ").Append(FormatFloat(settings.Timing.RepeatDelay)).AppendLine();
        sb.Append("RepeatInterval = ").Append(FormatFloat(settings.Timing.RepeatInterval)).AppendLine();
        sb.AppendLine("# Maximum time allowed between steps of a multi-step key sequence, in seconds");
        sb.Append("SequenceTimeout = ").Append(FormatFloat(settings.Timing.SequenceTimeout)).AppendLine();
    }

    /// <summary>Appends the complete commented specification and valid input reference for <c>Controls.toml</c>.</summary>
    internal static void AppendReference(StringBuilder sb, bool isMultiplayer)
    {
        sb.AppendLine();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# Reference: complete Controls.toml guide and valid input names");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("#");
        sb.AppendLine("# Action shapes (shown in the comment above each action):");
        sb.AppendLine("#   Button (Digital) : On/off press, plus 0..1 pressure for controller triggers.");
        sb.AppendLine("#                      Bind single inputs, combos, or sequences:");
        sb.AppendLine("#                        Pause = [\"Key.Escape\", \"Pad.Start\"]");
        sb.AppendLine("#                        Accelerate = [\"Key.W\", \"Pad.RT\"]");
        sb.AppendLine("#   1D Axis          : A single -1 to +1 direction (or scroll delta).");
        sb.AppendLine("#                      Bind a native 1D input directly (stick axis, trigger, wheel):");
        sb.AppendLine("#                        LeftPaddle = [\"Pad.LeftStickY\"]");
        sb.AppendLine("#                      Or pair two separate buttons with Negative (-1) and Positive (+1):");
        sb.AppendLine("#                        LeftPaddle = [{ Negative = \"Key.W\", Positive = \"Key.S\" }]");
        sb.AppendLine("#                      Swap Negative and Positive to reverse the direction.");
        sb.AppendLine("#                      Triggers also work paired smoothly: { Negative = \"Pad.LT\", Positive = \"Pad.RT\" }");
        sb.AppendLine("#   2D Direction     : An X/Y direction (movement, look, menu navigation).");
        sb.AppendLine("#                      Bind a native 2D input directly (thumbstick or mouse motion):");
        sb.AppendLine("#                        Navigate = [\"Pad.LeftStick\"]");
        sb.AppendLine("#                      Or stitch four buttons with Up, Down, Left, and Right:");
        sb.AppendLine("#                        Navigate = [{ Up = \"Key.W\", Down = \"Key.S\", Left = \"Key.A\", Right = \"Key.D\" }]");

        if (isMultiplayer)
        {
            sb.AppendLine("#");
            sb.AppendLine("# Player device assignment ([Players], used in local multiplayer games):");
            sb.AppendLine("#   AnyDevice           : Keyboard, mouse, and any connected controller.");
            sb.AppendLine("#   KeyboardMouse       : Keyboard and mouse only (ignores controllers).");
            sb.AppendLine("#   Gamepad1..Gamepad16 : 1st, 2nd, ... connected controller only.");
            sb.AppendLine("#   KeyboardAndGamepad1..KeyboardAndGamepad16 :");
            sb.AppendLine("#                         Keyboard, mouse, and the Nth connected controller.");
            sb.AppendLine("#   Example (Player 1 on keyboard, Player 2 on the only plugged-in controller):");
            sb.AppendLine("#     Player1 = \"KeyboardMouse\"");
            sb.AppendLine("#     Player2 = \"Gamepad1\"");
        }

        sb.AppendLine("#");
        sb.AppendLine("# Modifier matching (shown in the comment above each action):");
        sb.AppendLine("#   Exact modifiers      : Extra Shift/Ctrl/Alt/Super keys prevent matching");
        sb.AppendLine("#                          (so Ctrl+Key.S will not also trigger plain Key.S).");
        sb.AppendLine("#   Permissive modifiers : Extra modifiers are allowed (so holding Shift to sprint");
        sb.AppendLine("#                          does not block WASD movement).");
        sb.AppendLine("#");
        sb.AppendLine("# Keyboard keys (Key.<Name>, physical key position):");
        sb.AppendLine("#   Letters:    A .. Z");
        sb.AppendLine("#   Numbers:    D0 .. D9");
        sb.AppendLine("#   Function:   F1 .. F12");
        sb.AppendLine("#   Navigation: Up, Down, Left, Right, Home, End, PageUp, PageDown, Insert, Delete");
        sb.AppendLine("#   Editing:    Space, Enter, Tab, Backspace, Escape");
        sb.AppendLine("#   Symbols:    Apostrophe, Comma, Minus, Period, Slash, Semicolon, Equal,");
        sb.AppendLine("#               LeftBracket, Backslash, RightBracket, GraveAccent");
        sb.AppendLine("#   Modifiers:  LeftShift, RightShift, LeftControl, RightControl,");
        sb.AppendLine("#               LeftAlt, RightAlt, LeftSuper, RightSuper");
        sb.AppendLine("#   Locks/Misc: CapsLock, ScrollLock, NumLock, PrintScreen, Pause, Menu");
        sb.AppendLine("#   Numpad:     Keypad0 .. Keypad9, KeypadDecimal, KeypadDivide, KeypadMultiply,");
        sb.AppendLine("#               KeypadSubtract, KeypadAdd, KeypadEnter, KeypadEqual");
        sb.AppendLine("#");
        sb.AppendLine("# Layout letters (Char.<Letter>, matches the printed letter on your keyboard):");
        sb.AppendLine("#   Char.A .. Char.Z, Char.0 .. Char.9, or any single printed character");
        sb.AppendLine("#");
        sb.AppendLine("# Standalone modifiers or combo prefixes (combine with \"+\", e.g. \"Ctrl+Key.S\"):");
        sb.AppendLine("#   Ctrl, Shift, Alt, Super");
        sb.AppendLine("#   LeftCtrl, RightCtrl, LeftShift, RightShift, LeftAlt, RightAlt, LeftSuper, RightSuper");
        sb.AppendLine("#");
        sb.AppendLine("# Mouse (Mouse.<Name>):");
        sb.AppendLine("#   Buttons: Left, Right, Middle, Button4, Button5, Button6, Button7, Button8");
        sb.AppendLine("#   Wheel:   WheelUp, WheelDown, WheelLeft, WheelRight, WheelX, WheelY");
        sb.AppendLine("#   Motion:  Delta, DeltaX, DeltaY");
        sb.AppendLine("#");
        sb.AppendLine("# Controller (Pad.<Name>):");
        sb.AppendLine("#   Face:      A, B, X, Y (aliases: Cross, Circle, Square, Triangle)");
        sb.AppendLine("#   Shoulders: LB, RB, LT, RT (aliases: L1, R1, LeftTrigger, RightTrigger)");
        sb.AppendLine("#              LT and RT report smooth 0..1 trigger pressure as well as button presses.");
        sb.AppendLine("#   Sticks:    LeftStick, RightStick, LeftStickX, LeftStickY, RightStickX, RightStickY,");
        sb.AppendLine("#              LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight,");
        sb.AppendLine("#              RightStickUp, RightStickDown, RightStickLeft, RightStickRight, L3, R3");
        sb.AppendLine("#   D-Pad:     DPadUp, DPadDown, DPadLeft, DPadRight");
        sb.AppendLine("#   System:    Start, Back, Guide (aliases: Options, Menu, Select, View, Share, Home)");
        sb.AppendLine("#");
        sb.AppendLine("# Raw joystick (Joy.<Name>, for unmapped sticks and flight controllers):");
        sb.AppendLine("#   Joy.Button0 .. Joy.ButtonN, Joy.Axis0+, Joy.Axis0-, Joy.Hat0Up/Down/Left/Right");
        sb.AppendLine("#");
        sb.AppendLine("# Per-action options (replace the binding list with a table):");
        sb.AppendLine("#   Crouch = { Bindings = [\"Ctrl\", \"Pad.B\"], Mode = \"Toggle\" }");
        sb.AppendLine("#   Bindings    : Required list of inputs for this action.");
        sb.AppendLine("#   Mode        : \"Hold\" (active while held) or \"Toggle\" (press to turn on/off).");
        sb.AppendLine("#   Sensitivity : Multiplier for this action's speed or strength (1 = default).");
        sb.AppendLine("#   InvertX     : true or false; flips this action's horizontal or 1D axis.");
        sb.AppendLine("#   InvertY     : true or false; flips this action's vertical axis.");
        sb.AppendLine("#   HoldSeconds : Seconds to hold before a long-hold action triggers (default 0.3).");
        sb.AppendLine("#");
        sb.AppendLine("# Per-binding options (replace one entry inside [...] with a table):");
        sb.AppendLine("#   Action = [{ Input = \"Key.A\", Modifiers = \"Permissive\" }]");
        sb.AppendLine("#   Aim = [{ Input = \"Pad.RightStick\", Scale = 0.8, DeadzoneInner = 0.12, Curve = 2 }]");
        sb.AppendLine("#   Input         : Any single input string (or use Negative/Positive or Up/Down/Left/Right).");
        sb.AppendLine("#   Modifiers     : \"Exact\" or \"Permissive\" (overrides the action's default modifier rule).");
        sb.AppendLine("#   Scale         : Multiplies only this binding's output (1 = normal, 0.5 = half, 2 = double).");
        sb.AppendLine("#   Invert        : true or false; flips only this binding's direction.");
        sb.AppendLine("#   DeadzoneInner : Overrides the inner deadzone (0..1) for this stick or trigger binding.");
        sb.AppendLine("#   DeadzoneOuter : Overrides the outer deadzone (0..1) for this stick or trigger binding.");
        sb.AppendLine("#   Curve         : Response curve exponent (0.5..4; 1 = linear, 2 = finer control near center).");
    }

    internal static string FormatVec2(Vec2 v) => $"[{FormatFloat(v.X)}, {FormatFloat(v.Y)}]";
    internal static string FormatFloat(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    internal static string FormatBool(bool v) => v ? "true" : "false";

    internal static string Quote(string s)
    {
        var escaped = s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }
}
