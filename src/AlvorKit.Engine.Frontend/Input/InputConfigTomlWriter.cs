namespace AlvorKit;

/// <summary>Serializes an <see cref="InputBindingsDocument"/> into clean, hand-editable, commented TOML.</summary>
public static class InputConfigTomlWriter
{
    /// <summary>Formats <paramref name="document"/> as TOML, annotating non-QWERTY physical keys when <paramref name="keyboard"/> is supplied.</summary>
    public static string Serialize(InputBindingsDocument document, Keyboard? keyboard)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AlvorKit Controls Configuration (auto-generated — edit freely or delete to reset)");
        sb.AppendLine("# Physical keys use Key.* (ergonomic across keyboard layouts); printed layout letters use Char.*.");
        sb.AppendLine("# Multi-step sequences use commas (for example \"Ctrl+Key.K, Key.A\"). Use [] to explicitly unbind.");
        sb.Append("schema = ").Append(document.SchemaVersion).AppendLine();
        sb.Append("preset = ").Append(Quote(document.Preset)).AppendLine();
        sb.AppendLine();

        AppendSettings(sb, document.Settings);
        AppendActions(sb, document.Actions, keyboard);
        return sb.ToString();
    }

    private static void AppendSettings(StringBuilder sb, InputSettings settings)
    {
        sb.AppendLine("[settings]");
        sb.Append("glyph_style = ").Append(Quote(settings.Gamepad.GlyphPreference.ToString()))
            .AppendLine(" # Auto | Xbox | PlayStation | Nintendo | Generic");
        sb.Append("mouse_sensitivity = ").Append(FormatVec2(settings.Mouse.Sensitivity)).AppendLine();
        sb.Append("mouse_invert_x = ").Append(FormatBool(settings.Mouse.InvertX)).AppendLine();
        sb.Append("mouse_invert_y = ").Append(FormatBool(settings.Mouse.InvertY)).AppendLine();
        sb.Append("gamepad_sensitivity = ").Append(FormatVec2(settings.Gamepad.Sensitivity)).AppendLine();
        sb.Append("gamepad_invert_x = ").Append(FormatBool(settings.Gamepad.InvertX)).AppendLine();
        sb.Append("gamepad_invert_y = ").Append(FormatBool(settings.Gamepad.InvertY)).AppendLine();
        sb.Append("left_stick_deadzone = ").Append(FormatVec2(settings.Gamepad.LeftStickDeadzone)).AppendLine();
        sb.Append("right_stick_deadzone = ").Append(FormatVec2(settings.Gamepad.RightStickDeadzone)).AppendLine();
        sb.Append("deadzone_mode = ").Append(Quote(settings.Gamepad.DeadzoneMode.ToString())).AppendLine(" # Radial | Axial");
        sb.Append("trigger_threshold = ").Append(FormatVec2(settings.Gamepad.TriggerThreshold)).AppendLine(" # [press, release]");
        sb.Append("repeat_delay = ").Append(FormatFloat(settings.Timing.RepeatDelay)).AppendLine();
        sb.Append("repeat_interval = ").Append(FormatFloat(settings.Timing.RepeatInterval)).AppendLine();
        sb.Append("sequence_timeout = ").Append(FormatFloat(settings.Timing.SequenceTimeout)).AppendLine();
        sb.Append("gamepad_look_curve = ").Append(FormatFloat(settings.Timing.GamepadLookCurve)).AppendLine();
        sb.Append("gamepad_look_speed = ").Append(FormatFloat(settings.Timing.GamepadLookSpeed)).AppendLine();
    }

    private static void AppendActions(
        StringBuilder sb,
        IReadOnlyDictionary<InputActionId, InputActionOverride> actions,
        Keyboard? keyboard)
    {
        var byContext = new SortedDictionary<string, List<(string Name, InputActionOverride Entry)>>(StringComparer.Ordinal);

        foreach (var pair in actions)
        {
            if (!byContext.TryGetValue(pair.Key.Context, out var list))
            {
                list = [];
                byContext.Add(pair.Key.Context, list);
            }

            list.Add((pair.Key.Name, pair.Value));
        }

        foreach (var section in byContext)
        {
            sb.AppendLine();
            sb.Append("[actions.").Append(FormatKeyIdentifier(section.Key)).AppendLine("]");
            section.Value.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));

            for (var i = 0; i < section.Value.Count; i++)
            {
                var (name, entry) = section.Value[i];
                var hasOptions = entry.Behavior.HasValue
                    || entry.Sensitivity.HasValue
                    || entry.InvertX.HasValue
                    || entry.InvertY.HasValue
                    || entry.HoldMinSeconds.HasValue;

                sb.Append(FormatKeyIdentifier(name)).Append(" = ");

                if (!hasOptions)
                    AppendBindingList(sb, entry.Bindings);
                else
                {
                    sb.Append("{ bindings = ");
                    AppendBindingList(sb, entry.Bindings);

                    if (entry.Behavior.HasValue)
                        sb.Append(", mode = ").Append(Quote(entry.Behavior.Value.ToString()));

                    if (entry.Sensitivity.HasValue)
                        sb.Append(", sensitivity = ").Append(FormatFloat(entry.Sensitivity.Value));

                    if (entry.InvertX.HasValue)
                        sb.Append(", invert_x = ").Append(FormatBool(entry.InvertX.Value));

                    if (entry.InvertY.HasValue)
                        sb.Append(", invert_y = ").Append(FormatBool(entry.InvertY.Value));

                    if (entry.HoldMinSeconds.HasValue)
                        sb.Append(", hold_seconds = ").Append(FormatFloat(entry.HoldMinSeconds.Value));

                    sb.Append(" }");
                }

                AppendLayoutHint(sb, entry.Bindings, keyboard);
                sb.AppendLine();
            }
        }
    }

    private static void AppendBindingList(StringBuilder sb, InputBinding[] bindings)
    {
        if (bindings.Length == 0)
        {
            sb.Append("[]");
            return;
        }

        sb.Append('[');

        for (var i = 0; i < bindings.Length; i++)
        {
            if (i > 0)
                sb.Append(", ");

            AppendBinding(sb, bindings[i]);
        }

        sb.Append(']');
    }

    private static void AppendBinding(StringBuilder sb, InputBinding binding)
    {
        if (binding.Kind is InputBindingKind.Single or InputBindingKind.Sequence && binding.Processors.IsDefault)
        {
            sb.Append(Quote(binding.FormatToken()));
            return;
        }

        sb.Append("{ ");
        var steps = binding.Steps;

        if (binding.Kind == InputBindingKind.AxisComposite)
        {
            sb.Append("negative = ").Append(Quote(steps[0].FormatToken()))
                .Append(", positive = ").Append(Quote(steps[1].FormatToken()));
        }
        else if (binding.Kind == InputBindingKind.Vector2Composite)
        {
            sb.Append("up = ").Append(Quote(steps[0].FormatToken()))
                .Append(", down = ").Append(Quote(steps[1].FormatToken()))
                .Append(", left = ").Append(Quote(steps[2].FormatToken()))
                .Append(", right = ").Append(Quote(steps[3].FormatToken()));
        }
        else
        {
            sb.Append("input = ").Append(Quote(binding.FormatToken()));
        }

        var proc = binding.Processors;
        if (MathF.Abs(proc.Scale - 1f) > 0.0001f) sb.Append(", scale = ").Append(FormatFloat(proc.Scale));
        if (proc.Invert) sb.Append(", invert = true");
        if (proc.DeadzoneInner.HasValue) sb.Append(", deadzone_inner = ").Append(FormatFloat(proc.DeadzoneInner.Value));
        if (proc.DeadzoneOuter.HasValue) sb.Append(", deadzone_outer = ").Append(FormatFloat(proc.DeadzoneOuter.Value));
        if (proc.CurveExponent.HasValue) sb.Append(", curve = ").Append(FormatFloat(proc.CurveExponent.Value));
        if (proc.ModifierMatch.HasValue) sb.Append(", modifiers = ").Append(Quote(proc.ModifierMatch.Value.ToString()));
        sb.Append(" }");
    }

    private static void AppendLayoutHint(StringBuilder sb, InputBinding[] bindings, Keyboard? keyboard)
    {
        if (keyboard == null || bindings.Length == 0)
            return;

        Span<char> buf = stackalloc char[16];
        List<string>? diffs = null;

        for (var i = 0; i < bindings.Length; i++)
        {
            var steps = bindings[i].Steps;

            for (var s = 0; s < steps.Length; s++)
            {
                if (steps[s].Source != InputSourceKind.Key)
                    continue;

                var key = (Keys)steps[s].Code;

                if (key is < Keys.A or > Keys.Z)
                    continue;

                if (!keyboard.TryGetKeyName(key, buf, out var written) || written != 1)
                    continue;

                var printed = char.ToUpperInvariant(buf[0]);
                var qwerty = (char)('A' + (key - Keys.A));

                if (printed != qwerty)
                {
                    diffs ??= [];
                    var note = $"{qwerty}->{printed}";

                    if (!diffs.Contains(note))
                        diffs.Add(note);
                }
            }
        }

        if (diffs != null && diffs.Count > 0)
            sb.Append(" # physical layout: ").Append(string.Join(", ", diffs));
    }

    private static string FormatKeyIdentifier(string key)
    {
        for (var i = 0; i < key.Length; i++)
        {
            var c = key[i];

            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-')
                return Quote(key);
        }

        return key;
    }

    private static string FormatVec2(Vec2 v) => $"[{FormatFloat(v.X)}, {FormatFloat(v.Y)}]";
    private static string FormatFloat(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    private static string FormatBool(bool v) => v ? "true" : "false";
    private static string Quote(string s) => "\"" + s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
