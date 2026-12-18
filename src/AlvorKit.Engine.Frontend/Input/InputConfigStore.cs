namespace AlvorKit;

/// <summary>Parses, validates, serializes, and atomically persists <c>controls.toml</c> files.</summary>
public static class InputConfigStore
{
    /// <summary>Formats <paramref name="document"/> into human-editable TOML.</summary>
    public static string Serialize(InputBindingsDocument document) => InputConfigTomlWriter.Serialize(document, null);

    /// <summary>Formats <paramref name="document"/> into human-editable TOML with layout hints from <paramref name="keyboard"/>.</summary>
    public static string Serialize(InputBindingsDocument document, Keyboard keyboard) => InputConfigTomlWriter.Serialize(document, keyboard);

    /// <summary>Atomically writes <paramref name="document"/> to <paramref name="path"/> via a temporary file rename.</summary>
    public static void SaveAtomic(string path, InputBindingsDocument document, Keyboard? keyboard)
    {
        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temp = path + ".tmp";
        File.WriteAllText(temp, InputConfigTomlWriter.Serialize(document, keyboard), Encoding.UTF8);
        File.Move(temp, path, true);
    }

    /// <summary>Parses TOML text into an <see cref="InputBindingsDocument"/> while recording non-fatal entry diagnostics.</summary>
    public static bool TryParse(
        string text,
        List<InputConfigDiagnostic> diagnostics,
        [NotNullWhen(true)] out InputBindingsDocument? document)
    {
        diagnostics.Clear();
        document = null;

        if (!Toml.TryToModel<TomlTable>(text, out var root, out var tomlDiagnostics))
        {
            foreach (var diag in tomlDiagnostics)
                diagnostics.Add(new("root", string.Empty, diag.Message));

            return false;
        }

        var schema = TryReadInt(root, "schema", out var parsedSchema) ? parsedSchema : InputBindingsDocument.CurrentSchemaVersion;
        var preset = TryReadString(root, "preset", out var parsedPreset) ? parsedPreset : "default";
        var settings = root.TryGetValue("settings", out var rawSettings) && rawSettings is TomlTable settingsTable
            ? ParseSettings(settingsTable, diagnostics)
            : InputSettings.Default;

        var actions = new Dictionary<InputActionId, InputActionOverride>();

        if (root.TryGetValue("actions", out var rawActions) && rawActions is TomlTable actionsTable)
            ParseActions(actionsTable, actions, diagnostics);

        document = new(schema, preset, settings, actions);
        return true;
    }

    private static InputSettings ParseSettings(TomlTable table, List<InputConfigDiagnostic> diagnostics)
    {
        var mouse = InputMouseSettings.Default;
        var pad = InputGamepadSettings.Default;
        var timing = InputTimingSettings.Default;

        if (TryReadString(table, "glyph_style", out var glyphText))
        {
            if (Enum.TryParse<InputGlyphPreference>(glyphText, true, out var pref))
                pad = pad with { GlyphPreference = pref };
            else diagnostics.Add(new("settings", "glyph_style", $"Unknown glyph_style '{glyphText}'."));
        }

        if (TryReadVec2(table, "mouse_sensitivity", out var mouseSens)) mouse = mouse with { Sensitivity = mouseSens };
        if (TryReadBool(table, "mouse_invert_x", out var mInvX)) mouse = mouse with { InvertX = mInvX };
        if (TryReadBool(table, "mouse_invert_y", out var mInvY)) mouse = mouse with { InvertY = mInvY };
        if (TryReadVec2(table, "gamepad_sensitivity", out var padSens)) pad = pad with { Sensitivity = padSens };
        if (TryReadBool(table, "gamepad_invert_x", out var pInvX)) pad = pad with { InvertX = pInvX };
        if (TryReadBool(table, "gamepad_invert_y", out var pInvY)) pad = pad with { InvertY = pInvY };
        if (TryReadVec2(table, "left_stick_deadzone", out var ldz)) pad = pad with { LeftStickDeadzone = ldz };
        if (TryReadVec2(table, "right_stick_deadzone", out var rdz)) pad = pad with { RightStickDeadzone = rdz };

        if (TryReadString(table, "deadzone_mode", out var dzText))
        {
            if (Enum.TryParse<InputDeadzoneMode>(dzText, true, out var mode))
                pad = pad with { DeadzoneMode = mode };
            else diagnostics.Add(new("settings", "deadzone_mode", $"Unknown deadzone_mode '{dzText}'."));
        }

        if (TryReadVec2(table, "trigger_threshold", out var trig)) pad = pad with { TriggerThreshold = trig };
        if (TryReadFloat(table, "repeat_delay", out var rDelay)) timing = timing with { RepeatDelay = Math.Clamp(rDelay, 0.05f, 3f) };
        if (TryReadFloat(table, "repeat_interval", out var rInt)) timing = timing with { RepeatInterval = Math.Clamp(rInt, 0.02f, 2f) };
        if (TryReadFloat(table, "sequence_timeout", out var seqT)) timing = timing with { SequenceTimeout = Math.Clamp(seqT, 0.25f, 10f) };
        if (TryReadFloat(table, "gamepad_look_curve", out var curve)) timing = timing with { GamepadLookCurve = Math.Clamp(curve, 0.5f, 4f) };
        if (TryReadFloat(table, "gamepad_look_speed", out var speed)) timing = timing with { GamepadLookSpeed = Math.Clamp(speed, 10f, 5000f) };

        return new(mouse, pad, timing);
    }

    private static void ParseActions(
        TomlTable actionsTable,
        Dictionary<InputActionId, InputActionOverride> destination,
        List<InputConfigDiagnostic> diagnostics)
    {
        foreach (var ctxPair in actionsTable)
        {
            if (ctxPair.Value is not TomlTable ctxTable)
                continue;

            var section = $"actions.{ctxPair.Key}";

            foreach (var actionPair in ctxTable)
            {
                if (TryParseActionOverride(section, actionPair.Key, actionPair.Value, diagnostics, out var entry))
                    destination[new(ctxPair.Key, actionPair.Key)] = entry;
            }
        }
    }

    private static bool TryParseActionOverride(
        string section,
        string key,
        object raw,
        List<InputConfigDiagnostic> diagnostics,
        out InputActionOverride result)
    {
        result = default;

        if (raw is string singleToken)
        {
            if (!InputBindingTokenParser.TryParse(singleToken, out var parsed))
            {
                diagnostics.Add(new(section, key, $"Invalid binding token '{singleToken}'."));
                return false;
            }

            result = new([parsed], null, null, null, null, null);
            return true;
        }

        if (raw is TomlArray array)
        {
            var bindings = ParseBindingArray(section, key, array, diagnostics);
            result = new(bindings, null, null, null, null, null);
            return true;
        }

        if (raw is TomlTable table)
        {
            InputBinding[] bindings = [];

            if (table.TryGetValue("bindings", out var rawBindings) && rawBindings is TomlArray bindingArray)
                bindings = ParseBindingArray(section, key, bindingArray, diagnostics);
            else if (TryParseBindingObject(section, key, table, diagnostics, out var inlineBinding))
            {
                result = new([inlineBinding], null, null, null, null, null);
                return true;
            }

            InputBehaviorMode? behavior = null;

            if (TryReadString(table, "mode", out var modeText))
            {
                if (Enum.TryParse<InputBehaviorMode>(modeText, true, out var parsedMode))
                    behavior = parsedMode;
                else diagnostics.Add(new(section, key, $"Unknown action mode '{modeText}'."));
            }

            float? sens = TryReadFloat(table, "sensitivity", out var s) ? s : null;
            bool? invX = TryReadBool(table, "invert_x", out var ix) ? ix : null;
            bool? invY = TryReadBool(table, "invert_y", out var iy) ? iy : null;
            float? hold = TryReadFloat(table, "hold_seconds", out var h) ? h : null;
            result = new(bindings, behavior, sens, invX, invY, hold);
            return true;
        }

        diagnostics.Add(new(section, key, "Expected binding string, array, or table."));
        return false;
    }

    private static InputBinding[] ParseBindingArray(
        string section, string key, TomlArray array, List<InputConfigDiagnostic> diagnostics)
    {
        var list = new List<InputBinding>(array.Count);

        for (var i = 0; i < array.Count; i++)
        {
            var item = array[i];

            if (item is string token)
            {
                if (InputBindingTokenParser.TryParse(token, out var parsed))
                    list.Add(parsed);
                else diagnostics.Add(new(section, key, $"Invalid binding token '{token}'."));
            }
            else if (item is TomlTable table && TryParseBindingObject(section, key, table, diagnostics, out var composite))
            {
                list.Add(composite);
            }
            else
            {
                diagnostics.Add(new(section, key, $"Unsupported binding entry at index {i}."));
            }
        }

        return [.. list];
    }

    private static bool TryParseBindingObject(
        string section,
        string key,
        TomlTable table,
        List<InputConfigDiagnostic> diagnostics,
        [NotNullWhen(true)] out InputBinding? binding)
    {
        binding = null;
        var procs = ParseProcessors(table);

        if (TryReadString(table, "up", out var up) && TryReadString(table, "down", out var down)
            && TryReadString(table, "left", out var left) && TryReadString(table, "right", out var right))
        {
            if (InputBindingTokenParser.TryParseStep(up, out var su)
                && InputBindingTokenParser.TryParseStep(down, out var sd)
                && InputBindingTokenParser.TryParseStep(left, out var sl)
                && InputBindingTokenParser.TryParseStep(right, out var sr))
            {
                binding = InputBinding.Vec2(su, sd, sl, sr).WithProcessors(procs);
                return true;
            }

            diagnostics.Add(new(section, key, "Invalid 2D composite binding step."));
            return false;
        }

        if (TryReadString(table, "negative", out var neg) && TryReadString(table, "positive", out var pos))
        {
            if (InputBindingTokenParser.TryParseStep(neg, out var sn) && InputBindingTokenParser.TryParseStep(pos, out var sp))
            {
                binding = InputBinding.Axis(sn, sp).WithProcessors(procs);
                return true;
            }

            diagnostics.Add(new(section, key, "Invalid 1D composite binding step."));
            return false;
        }

        if (TryReadString(table, "input", out var inputToken))
        {
            if (InputBindingTokenParser.TryParse(inputToken, out var inner))
            {
                binding = inner.WithProcessors(procs);
                return true;
            }

            diagnostics.Add(new(section, key, $"Invalid input token '{inputToken}'."));
        }

        return false;
    }

    private static InputBindingProcessors ParseProcessors(TomlTable table)
    {
        var scale = TryReadFloat(table, "scale", out var s) ? s : 1f;
        var invert = TryReadBool(table, "invert", out var inv) && inv;
        float? dzIn = TryReadFloat(table, "deadzone_inner", out var di) ? di : null;
        float? dzOut = TryReadFloat(table, "deadzone_outer", out var doVal) ? doVal : null;
        float? curve = TryReadFloat(table, "curve", out var cv) ? cv : null;
        InputModifierMatch? mods = TryReadString(table, "modifiers", out var mt)
            && Enum.TryParse<InputModifierMatch>(mt, true, out var parsedMods) ? parsedMods : null;
        return new(scale, invert, dzIn, dzOut, curve, mods);
    }

    private static bool TryReadString(TomlTable table, string key, out string value)
    {
        if (table.TryGetValue(key, out var raw) && raw is string s) { value = s; return true; }
        value = string.Empty;
        return false;
    }

    private static bool TryReadBool(TomlTable table, string key, out bool value)
    {
        if (table.TryGetValue(key, out var raw) && raw is bool b) { value = b; return true; }
        value = false;
        return false;
    }

    private static bool TryReadInt(TomlTable table, string key, out int value)
    {
        if (table.TryGetValue(key, out var raw) && raw is long l && l >= int.MinValue && l <= int.MaxValue) { value = (int)l; return true; }
        value = 0;
        return false;
    }

    private static bool TryReadFloat(TomlTable table, string key, out float value)
    {
        if (table.TryGetValue(key, out var raw))
        {
            if (raw is double d && double.IsFinite(d)) { value = (float)d; return true; }
            if (raw is long l) { value = l; return true; }
        }

        value = 0f;
        return false;
    }

    private static bool TryReadVec2(TomlTable table, string key, out Vec2 value)
    {
        if (table.TryGetValue(key, out var raw) && raw is TomlArray arr && arr.Count == 2
            && TryConvertFloat(arr[0], out var x) && TryConvertFloat(arr[1], out var y))
        {
            value = new(x, y);
            return true;
        }

        value = default;
        return false;
    }

    private static bool TryConvertFloat(object? raw, out float value)
    {
        if (raw is double d && double.IsFinite(d)) { value = (float)d; return true; }
        if (raw is long l) { value = l; return true; }
        value = 0f;
        return false;
    }
}
