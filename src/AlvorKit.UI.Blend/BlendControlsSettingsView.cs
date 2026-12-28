namespace AlvorKit;

/// <summary>Builds Basic Settings, Advanced Tuning, and multiplayer Players routing for <see cref="BlendControlsMenu"/>.</summary>
internal class BlendControlsSettingsView(BlendUi blend, ControlsMenuState menu, BlendControlsState view)
{
    private static readonly BlendDropdownItem[] GlyphItems =
    [
        new("Auto"), new("Xbox"), new("PlayStation"), new("Nintendo"), new("Generic")
    ];

    private static readonly BlendDropdownItem[] DeadzoneModeItems =
    [
        new("Radial"), new("Axial")
    ];

    /// <summary>Populates <paramref name="content"/> with KBM or Controller settings (Basic or Advanced).</summary>
    internal void RebuildSettings(EntMut content, BlendDropdownHandle popup)
    {
        NodesClear(content);

        if (view.IsController)
        {
            if (view.AdvancedSettingsOpen) BuildPadAdvanced(content, popup);
            else BuildPadBasic(content, popup);
        }
        else
        {
            if (view.AdvancedSettingsOpen) BuildKbmAdvanced(content);
            else BuildKbmBasic(content);
        }
    }

    /// <summary>Populates <paramref name="content"/> with local multiplayer device routing dropdowns.</summary>
    internal void RebuildPlayers(EntMut content, BlendDropdownHandle popup)
    {
        NodesClear(content);
        var s = blend.S;
        var items = BuildPlayerRoutingItems(out var routings);

        Node(content)
            .Mutate(s.EmphasisLabel)
            .TextV("Local Player Device Routing");

        for (var p = 0; p < menu.Actions.PlayerCount; p++)
        {
            var playerIndex = p;
            var picker = blend.Fields.DropdownField(
                content,
                popup,
                $"Player {p + 1}",
                items,
                () => Math.Max(0, routings.IndexOf(menu.Actions.PlayerRoutings[playerIndex])),
                idx => menu.SetPlayerRouting(playerIndex, routings[idx]));
            picker.Mutate().SizeRelativeV((1, 0)).SizeV((0, s.Metrics.FieldHeight));
        }
    }

    private void BuildKbmBasic(EntMut content)
    {
        var s = blend.S;
        Node(content).Mutate(s.EmphasisLabel).TextV("Keyboard & Mouse Settings");

        AddSlider(content, "Mouse Sensitivity", 0.1f, 5f, 0.05f, "0.00",
            () => menu.Actions.Settings.Mouse.Sensitivity.X,
            v => UpdateSettings(cur => cur with { Mouse = cur.Mouse with { Sensitivity = (v, v) } }));

        AddCheckbox(content, "Invert Mouse Y",
            () => menu.Actions.Settings.Mouse.InvertY,
            () => UpdateSettings(cur => cur with { Mouse = cur.Mouse with { InvertY = !cur.Mouse.InvertY } }));

        AddCheckbox(content, "Invert Mouse X",
            () => menu.Actions.Settings.Mouse.InvertX,
            () => UpdateSettings(cur => cur with { Mouse = cur.Mouse with { InvertX = !cur.Mouse.InvertX } }));

        MountSettingsFooter(content, () => UpdateSettings(cur => cur with { Mouse = InputMouseSettings.Default }));
    }

    private void BuildKbmAdvanced(EntMut content)
    {
        var s = blend.S;
        MountAdvancedHeader(content, "Advanced Keyboard & Mouse");

        AddSlider(content, "Mouse Sensitivity X", 0.1f, 5f, 0.05f, "0.00",
            () => menu.Actions.Settings.Mouse.Sensitivity.X,
            v => UpdateSettings(cur => cur with { Mouse = cur.Mouse with { Sensitivity = (v, cur.Mouse.Sensitivity.Y) } }));

        AddSlider(content, "Mouse Sensitivity Y", 0.1f, 5f, 0.05f, "0.00",
            () => menu.Actions.Settings.Mouse.Sensitivity.Y,
            v => UpdateSettings(cur => cur with { Mouse = cur.Mouse with { Sensitivity = (cur.Mouse.Sensitivity.X, v) } }));

        Node(content).Mutate(s.MutedLabel).TextV($"Detected Keyboard Layout: {menu.DetectedKeyboardLayoutLabel}");
        AddTimingFields(content);

        Node(content)
            .Mutate(s.Button)
            .TextV("Reset Advanced Defaults")
            .OnClickF(() => UpdateSettings(cur => cur with
            {
                Mouse = cur.Mouse with { Sensitivity = Vec2.One },
                Timing = InputTimingSettings.Default
            }));
    }

    private void BuildPadBasic(EntMut content, BlendDropdownHandle popup)
    {
        var s = blend.S;
        Node(content).Mutate(s.EmphasisLabel).TextV("Controller Settings");

        AddSlider(content, "Look Sensitivity", 0.1f, 5f, 0.05f, "0.00",
            () => menu.Actions.Settings.Gamepad.Sensitivity.X,
            v => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { Sensitivity = (v, v) } }));

        AddCheckbox(content, "Invert Look Y",
            () => menu.Actions.Settings.Gamepad.InvertY,
            () => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { InvertY = !cur.Gamepad.InvertY } }));

        AddCheckbox(content, "Invert Look X",
            () => menu.Actions.Settings.Gamepad.InvertX,
            () => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { InvertX = !cur.Gamepad.InvertX } }));

        var glyphs = blend.Fields.DropdownField(
            content, popup, "Button Prompts", GlyphItems,
            () => (int)menu.Actions.Settings.Gamepad.GlyphPreference,
            idx => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { GlyphPreference = (InputGlyphPreference)idx } }));
        glyphs.Mutate().SizeRelativeV((1, 0)).SizeV((0, s.Metrics.FieldHeight));

        MountSettingsFooter(content, () => UpdateSettings(cur => cur with
        {
            Gamepad = InputGamepadSettings.Default,
            Timing = cur.Timing with
            {
                GamepadLookCurve = InputTimingSettings.Default.GamepadLookCurve,
                GamepadLookSpeed = InputTimingSettings.Default.GamepadLookSpeed
            }
        }));
    }

    private void BuildPadAdvanced(EntMut content, BlendDropdownHandle popup)
    {
        var s = blend.S;
        MountAdvancedHeader(content, "Advanced Controller Tuning");

        AddSlider(content, "Look Sensitivity X", 0.1f, 5f, 0.05f, "0.00",
            () => menu.Actions.Settings.Gamepad.Sensitivity.X,
            v => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { Sensitivity = (v, cur.Gamepad.Sensitivity.Y) } }));

        AddSlider(content, "Look Sensitivity Y", 0.1f, 5f, 0.05f, "0.00",
            () => menu.Actions.Settings.Gamepad.Sensitivity.Y,
            v => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { Sensitivity = (cur.Gamepad.Sensitivity.X, v) } }));

        AddSlider(content, "Trigger Press Threshold", 0.05f, 0.95f, 0.05f, "0.00",
            () => menu.Actions.Settings.Gamepad.TriggerThreshold.X,
            v => UpdateSettings(cur => cur with
            {
                Gamepad = cur.Gamepad with
                {
                    TriggerThreshold = (v, MathF.Min(cur.Gamepad.TriggerThreshold.Y, MathF.Max(0.01f, v - 0.05f)))
                }
            }));

        AddSlider(content, "Trigger Release Threshold", 0.01f, 0.90f, 0.05f, "0.00",
            () => menu.Actions.Settings.Gamepad.TriggerThreshold.Y,
            v => UpdateSettings(cur => cur with
            {
                Gamepad = cur.Gamepad with
                {
                    TriggerThreshold = (cur.Gamepad.TriggerThreshold.X, MathF.Min(v, cur.Gamepad.TriggerThreshold.X))
                }
            }));

        var mode = blend.Fields.DropdownField(
            content, popup, "Deadzone Geometry", DeadzoneModeItems,
            () => (int)menu.Actions.Settings.Gamepad.DeadzoneMode,
            idx => UpdateSettings(cur => cur with { Gamepad = cur.Gamepad with { DeadzoneMode = (InputDeadzoneMode)idx } }));
        mode.Mutate().SizeRelativeV((1, 0)).SizeV((0, s.Metrics.FieldHeight));

        AddDeadzoneFields(content, true);
        AddDeadzoneFields(content, false);

        AddSlider(content, "Look Curve Exponent", 0.5f, 4f, 0.1f, "0.00",
            () => menu.Actions.Settings.Timing.GamepadLookCurve,
            v => UpdateSettings(cur => cur with { Timing = cur.Timing with { GamepadLookCurve = v } }));

        AddSlider(content, "Max Look Speed (deg/s)", 30f, 1200f, 10f, "0",
            () => menu.Actions.Settings.Timing.GamepadLookSpeed,
            v => UpdateSettings(cur => cur with { Timing = cur.Timing with { GamepadLookSpeed = v } }));

        AddTimingFields(content);

        Node(content)
            .Mutate(s.Button)
            .TextV("Reset Advanced Defaults")
            .OnClickF(() => UpdateSettings(cur => cur with
            {
                Gamepad = InputGamepadSettings.Default with { GlyphPreference = cur.Gamepad.GlyphPreference },
                Timing = InputTimingSettings.Default
            }));
    }

    private void AddDeadzoneFields(EntMut content, bool left)
    {
        var label = left ? "Left Stick" : "Right Stick";
        AddSlider(content, $"{label} Inner Deadzone", 0f, 0.6f, 0.01f, "0.00",
            () => left ? menu.Actions.Settings.Gamepad.LeftStickDeadzone.X : menu.Actions.Settings.Gamepad.RightStickDeadzone.X,
            v => UpdateSettings(cur => cur with
            {
                Gamepad = left
                    ? cur.Gamepad with { LeftStickDeadzone = (v, MathF.Max(cur.Gamepad.LeftStickDeadzone.Y, v + 0.05f)) }
                    : cur.Gamepad with { RightStickDeadzone = (v, MathF.Max(cur.Gamepad.RightStickDeadzone.Y, v + 0.05f)) }
            }));

        AddSlider(content, $"{label} Outer Deadzone", 0.4f, 1f, 0.01f, "0.00",
            () => left ? menu.Actions.Settings.Gamepad.LeftStickDeadzone.Y : menu.Actions.Settings.Gamepad.RightStickDeadzone.Y,
            v => UpdateSettings(cur => cur with
            {
                Gamepad = left
                    ? cur.Gamepad with { LeftStickDeadzone = (MathF.Min(cur.Gamepad.LeftStickDeadzone.X, v - 0.05f), v) }
                    : cur.Gamepad with { RightStickDeadzone = (MathF.Min(cur.Gamepad.RightStickDeadzone.X, v - 0.05f), v) }
            }));
    }

    private void AddTimingFields(EntMut content)
    {
        AddSlider(content, "Repeat Delay (s)", 0.05f, 1.5f, 0.02f, "0.00",
            () => menu.Actions.Settings.Timing.RepeatDelay,
            v => UpdateSettings(cur => cur with { Timing = cur.Timing with { RepeatDelay = v } }));

        AddSlider(content, "Repeat Interval (s)", 0.02f, 0.5f, 0.01f, "0.00",
            () => menu.Actions.Settings.Timing.RepeatInterval,
            v => UpdateSettings(cur => cur with { Timing = cur.Timing with { RepeatInterval = v } }));

        AddSlider(content, "Sequence Timeout (s)", 0.25f, 5f, 0.1f, "0.00",
            () => menu.Actions.Settings.Timing.SequenceTimeout,
            v => UpdateSettings(cur => cur with { Timing = cur.Timing with { SequenceTimeout = v } }));
    }

    private void MountSettingsFooter(EntMut content, Action reset)
    {
        var s = blend.S;
        Node(content, out var row).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(row).Mutate(s.ActiveButton).TextV("Advanced Settings").OnClickF(() => view.SetAdvancedSettings(true));
            Node(row).Mutate(s.Button).TextV("Reset Settings").OnClickF(reset);
        }
    }

    private void MountAdvancedHeader(EntMut content, string title)
    {
        var s = blend.S;
        Node(content, out var row).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(row).Mutate(s.Button).TextV("< Back").OnClickF(() => view.SetAdvancedSettings(false));
            Node(row).Mutate(s.EmphasisLabel).TextV(title);
        }
    }

    private void AddSlider(
        EntMut parent, string label, float min, float max, float step, string format, Func<float> get, Action<float> set)
    {
        var field = blend.Fields.SliderField(parent, new()
        {
            Label = label, Get = get, Set = set, Min = min, Max = max, Step = step, Format = format
        });
        field.Mutate().SizeRelativeV((1, 0)).SizeV((0, blend.S.Metrics.FieldHeight));
    }

    private void AddCheckbox(EntMut parent, string label, Func<bool> get, Action toggle) =>
        blend.Fields.Checkbox(parent, label, get, toggle);

    private void UpdateSettings(Func<InputSettings, InputSettings> mutator) =>
        menu.Actions.Settings = mutator(menu.Actions.Settings);

    private static List<BlendDropdownItem> BuildPlayerRoutingItems(out List<InputPlayerRouting> routings)
    {
        routings = [InputPlayerRouting.AnyDevice, InputPlayerRouting.KeyboardMouseOnly];
        var items = new List<BlendDropdownItem> { new("Any Device"), new("Keyboard & Mouse") };

        for (var i = 0; i < 8; i++)
        {
            routings.Add(InputPlayerRouting.GamepadOnly(i));
            items.Add(new($"Gamepad {i + 1}"));
            routings.Add(InputPlayerRouting.KeyboardAndGamepad(i));
            items.Add(new($"KBM + Gamepad {i + 1}"));
        }

        return items;
    }
}
