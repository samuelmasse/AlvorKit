namespace AlvorKit;

/// <summary>Parses, validates, serializes, and atomically persists <c>Controls.toml</c> files.</summary>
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
                diagnostics.Add(new("Root", string.Empty, diag.Message));

            return false;
        }

        var settings = root.TryGetValue("Settings", out var rawSettings) && rawSettings is TomlTable settingsTable
            ? ParseSettings(settingsTable, diagnostics)
            : InputSettings.Default;

        var actions = new Dictionary<InputActionId, InputActionOverride>();

        if (root.TryGetValue("Actions", out var rawActions) && rawActions is TomlTable actionsTable)
            ParseActions(actionsTable, actions, diagnostics);

        var players = root.TryGetValue("Players", out var rawPlayers) && rawPlayers is TomlTable playersTable
            ? ParsePlayers(playersTable, diagnostics)
            : [];

        document = new(settings, actions, players);
        return true;
    }

    private static InputSettings ParseSettings(TomlTable table, List<InputConfigDiagnostic> diagnostics)
    {
        var mouse = InputMouseSettings.Default;
        var pad = InputGamepadSettings.Default;
        var timing = InputTimingSettings.Default;

        if (TryReadString(table, "GlyphStyle", out var glyphText))
        {
            if (Enum.TryParse<InputGlyphPreference>(glyphText, true, out var pref))
                pad = pad with { GlyphPreference = pref };
            else diagnostics.Add(new("Settings", "GlyphStyle", $"Unknown GlyphStyle '{glyphText}'."));
        }

        if (TryReadVec2(table, "MouseSensitivity", out var mouseSens)) mouse = mouse with { Sensitivity = mouseSens };
        if (TryReadBool(table, "MouseInvertX", out var mInvX)) mouse = mouse with { InvertX = mInvX };
        if (TryReadBool(table, "MouseInvertY", out var mInvY)) mouse = mouse with { InvertY = mInvY };
        if (TryReadVec2(table, "GamepadSensitivity", out var padSens)) pad = pad with { Sensitivity = padSens };
        if (TryReadBool(table, "GamepadInvertX", out var pInvX)) pad = pad with { InvertX = pInvX };
        if (TryReadBool(table, "GamepadInvertY", out var pInvY)) pad = pad with { InvertY = pInvY };
        if (TryReadVec2(table, "LeftStickDeadzone", out var ldz)) pad = pad with { LeftStickDeadzone = ldz };
        if (TryReadVec2(table, "RightStickDeadzone", out var rdz)) pad = pad with { RightStickDeadzone = rdz };

        if (TryReadString(table, "DeadzoneMode", out var dzText))
        {
            if (Enum.TryParse<InputDeadzoneMode>(dzText, true, out var mode))
                pad = pad with { DeadzoneMode = mode };
            else diagnostics.Add(new("Settings", "DeadzoneMode", $"Unknown DeadzoneMode '{dzText}'."));
        }

        if (TryReadVec2(table, "TriggerThreshold", out var trig)) pad = pad with { TriggerThreshold = trig };
        if (TryReadFloat(table, "RepeatDelay", out var rDelay)) timing = timing with { RepeatDelay = Math.Clamp(rDelay, 0.05f, 3f) };
        if (TryReadFloat(table, "RepeatInterval", out var rInt)) timing = timing with { RepeatInterval = Math.Clamp(rInt, 0.02f, 2f) };
        if (TryReadFloat(table, "SequenceTimeout", out var seqT)) timing = timing with { SequenceTimeout = Math.Clamp(seqT, 0.25f, 10f) };
        if (TryReadFloat(table, "GamepadLookCurve", out var curve)) timing = timing with { GamepadLookCurve = Math.Clamp(curve, 0.5f, 4f) };
        if (TryReadFloat(table, "GamepadLookSpeed", out var speed)) timing = timing with { GamepadLookSpeed = Math.Clamp(speed, 10f, 5000f) };

        return new(mouse, pad, timing);
    }

    private static InputPlayerRouting[] ParsePlayers(TomlTable table, List<InputConfigDiagnostic> diagnostics)
    {
        var maxIndex = -1;
        Dictionary<int, InputPlayerRouting> parsed = [];

        foreach (var pair in table)
        {
            if (!pair.Key.StartsWith("Player", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(pair.Key[6..], NumberStyles.None, CultureInfo.InvariantCulture, out var oneBased)
                || oneBased < 1 || oneBased > Gamepads.MaxSlots)
            {
                diagnostics.Add(new("Players", pair.Key, $"Expected Player1..Player{Gamepads.MaxSlots}."));
                continue;
            }

            if (pair.Value is not string token || !InputPlayerRouting.TryParseToken(token, out var routing))
            {
                diagnostics.Add(new("Players", pair.Key, $"Invalid player routing '{pair.Value}'."));
                continue;
            }

            var zeroBased = oneBased - 1;
            parsed[zeroBased] = routing;

            if (zeroBased > maxIndex)
                maxIndex = zeroBased;
        }

        if (maxIndex < 0)
            return [];

        var result = new InputPlayerRouting[maxIndex + 1];

        for (var i = 0; i < result.Length; i++)
            result[i] = parsed.TryGetValue(i, out var routing) ? routing : InputPlayerRouting.AnyDevice;

        return result;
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

            var section = $"Actions.{ctxPair.Key}";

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

            if (table.TryGetValue("Bindings", out var rawBindings) && rawBindings is TomlArray bindingArray)
                bindings = ParseBindingArray(section, key, bindingArray, diagnostics);
            else if (TryParseBindingObject(section, key, table, diagnostics, out var inlineBinding))
            {
                result = new([inlineBinding], null, null, null, null, null);
                return true;
            }

            InputBehaviorMode? behavior = null;

            if (TryReadString(table, "Mode", out var modeText))
            {
                if (Enum.TryParse<InputBehaviorMode>(modeText, true, out var parsedMode))
                    behavior = parsedMode;
                else diagnostics.Add(new(section, key, $"Unknown action Mode '{modeText}'."));
            }

            float? sens = TryReadFloat(table, "Sensitivity", out var s) ? s : null;
            bool? invX = TryReadBool(table, "InvertX", out var ix) ? ix : null;
            bool? invY = TryReadBool(table, "InvertY", out var iy) ? iy : null;
            float? hold = TryReadFloat(table, "HoldSeconds", out var h) ? h : null;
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

        var hasVec2Key = table.ContainsKey("Up") || table.ContainsKey("Down")
            || table.ContainsKey("Left") || table.ContainsKey("Right");

        if (hasVec2Key)
        {
            if (TryReadOptionalStep(table, "Up", out var su)
                && TryReadOptionalStep(table, "Down", out var sd)
                && TryReadOptionalStep(table, "Left", out var sl)
                && TryReadOptionalStep(table, "Right", out var sr)
                && (!su.IsEmpty || !sd.IsEmpty || !sl.IsEmpty || !sr.IsEmpty))
            {
                binding = InputBinding.Vec2(su, sd, sl, sr).WithProcessors(procs);
                return true;
            }

            diagnostics.Add(new(section, key, "Invalid 2D composite binding step."));
            return false;
        }

        if (table.ContainsKey("Negative") || table.ContainsKey("Positive"))
        {
            if (TryReadOptionalStep(table, "Negative", out var sn)
                && TryReadOptionalStep(table, "Positive", out var sp)
                && (!sn.IsEmpty || !sp.IsEmpty))
            {
                binding = InputBinding.Axis(sn, sp).WithProcessors(procs);
                return true;
            }

            diagnostics.Add(new(section, key, "Invalid 1D composite binding step."));
            return false;
        }

        if (TryReadString(table, "Input", out var inputToken))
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
        var scale = TryReadFloat(table, "Scale", out var s) ? s : 1f;
        var invert = TryReadBool(table, "Invert", out var inv) && inv;
        float? dzIn = TryReadFloat(table, "DeadzoneInner", out var di) ? di : null;
        float? dzOut = TryReadFloat(table, "DeadzoneOuter", out var doVal) ? doVal : null;
        float? curve = TryReadFloat(table, "Curve", out var cv) ? cv : null;
        InputModifierMatch? mods = TryReadString(table, "Modifiers", out var mt)
            && Enum.TryParse<InputModifierMatch>(mt, true, out var parsedMods) ? parsedMods : null;
        return new(scale, invert, dzIn, dzOut, curve, mods);
    }

    private static bool TryReadOptionalStep(TomlTable table, string key, out InputStep step)
    {
        step = default;

        if (!table.TryGetValue(key, out var raw))
            return true;

        if (raw is not string token)
            return false;

        if (string.IsNullOrWhiteSpace(token))
            return true;

        return InputBindingTokenParser.TryParseStep(token, out step);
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
