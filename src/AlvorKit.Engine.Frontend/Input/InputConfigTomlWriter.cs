namespace AlvorKit;

/// <summary>Serializes an <see cref="InputBindingsDocument"/> into clean, hand-editable, commented PascalCase TOML.</summary>
public static class InputConfigTomlWriter
{
    /// <summary>Formats <paramref name="document"/> as TOML with optional layout hints from <paramref name="keyboard"/>.</summary>
    public static string Serialize(InputBindingsDocument document, Keyboard? keyboard)
    {
        var isMultiplayer = document.Players.Count > 1;
        var sb = new StringBuilder();
        InputConfigTomlGuide.AppendHeader(sb, isMultiplayer);
        InputConfigTomlGuide.AppendPlayers(sb, document.Players);
        AppendActions(sb, document, isMultiplayer, keyboard);
        InputConfigTomlGuide.AppendSettings(sb, document.Settings);
        InputConfigTomlGuide.AppendReference(sb, isMultiplayer);
        return sb.ToString();
    }

    private static void AppendActions(StringBuilder sb, InputBindingsDocument document, bool isMultiplayer, Keyboard? keyboard)
    {
        Dictionary<string, List<(InputActionId Id, InputActionOverride Entry)>> byContext = [];

        foreach (var pair in document.Actions)
        {
            if (!byContext.TryGetValue(pair.Key.Context, out var list))
            {
                list = [];
                byContext.Add(pair.Key.Context, list);
            }

            list.Add((pair.Key, pair.Value));
        }

        var orderedContexts = new List<string>(byContext.Keys);
        orderedContexts.Sort(CompareContextOrder);

        for (var c = 0; c < orderedContexts.Count; c++)
        {
            var context = orderedContexts[c];
            var entries = byContext[context];
            entries.Sort(static (a, b) => string.CompareOrdinal(a.Id.Name, b.Id.Name));

            sb.AppendLine();
            sb.Append("# ").AppendLine(GetSectionHeading(context));
            sb.Append("[Actions.").Append(FormatKeyIdentifier(context)).AppendLine("]");

            for (var i = 0; i < entries.Count; i++)
            {
                var (id, entry) = entries[i];
                var hasMeta = document.Metadata.TryGetValue(id, out var meta);

                if (i > 0 && hasMeta)
                    sb.AppendLine();

                if (hasMeta)
                    AppendActionComment(sb, meta, isMultiplayer);

                AppendActionEntry(sb, id.Name, entry, keyboard);
            }
        }
    }

    private static void AppendActionComment(StringBuilder sb, InputActionMetadata meta, bool isMultiplayer)
    {
        sb.Append("# ").Append(meta.DisplayName).Append(" | ");

        if (meta.Kind == InputActionKind.Digital)
            sb.Append(meta.Behavior == InputBehaviorMode.Toggle ? "Button (Toggle)" : "Button");
        else if (meta.Kind == InputActionKind.Axis)
        {
            if (!string.IsNullOrWhiteSpace(meta.NegativeLabel) && !string.IsNullOrWhiteSpace(meta.PositiveLabel))
                sb.Append("1D Axis (Negative = ").Append(meta.NegativeLabel).Append(", Positive = ").Append(meta.PositiveLabel).Append(')');
            else sb.Append("1D Axis");
        }
        else sb.Append(meta.IsDelta ? "2D Look (Delta)" : "2D Direction (Up, Down, Left, Right)");

        if (isMultiplayer)
            sb.Append(" | ").Append(meta.PlayerIndex >= 0 ? $"Player {meta.PlayerIndex + 1}" : "Any player");

        sb.Append(" | ").AppendLine(meta.ModifierMatch == InputModifierMatch.Permissive ? "Permissive modifiers" : "Exact modifiers");
    }

    private static void AppendActionEntry(StringBuilder sb, string name, InputActionOverride entry, Keyboard? keyboard)
    {
        var hasOptions = entry.Behavior.HasValue
            || entry.Sensitivity.HasValue
            || entry.InvertX.HasValue
            || entry.InvertY.HasValue
            || entry.HoldMinSeconds.HasValue;

        sb.Append(FormatKeyIdentifier(name)).Append(" = ");

        if (!hasOptions)
            AppendBindingList(sb, entry.Bindings, true);
        else
        {
            sb.Append("{ Bindings = ");
            AppendBindingList(sb, entry.Bindings, false);

            if (entry.Behavior.HasValue)
                sb.Append(", Mode = ").Append(InputConfigTomlGuide.Quote(entry.Behavior.Value.ToString()));

            if (entry.Sensitivity.HasValue)
                sb.Append(", Sensitivity = ").Append(InputConfigTomlGuide.FormatFloat(entry.Sensitivity.Value));

            if (entry.InvertX.HasValue)
                sb.Append(", InvertX = ").Append(InputConfigTomlGuide.FormatBool(entry.InvertX.Value));

            if (entry.InvertY.HasValue)
                sb.Append(", InvertY = ").Append(InputConfigTomlGuide.FormatBool(entry.InvertY.Value));

            if (entry.HoldMinSeconds.HasValue)
                sb.Append(", HoldSeconds = ").Append(InputConfigTomlGuide.FormatFloat(entry.HoldMinSeconds.Value));

            sb.Append(" }");
        }

        AppendLayoutHint(sb, entry.Bindings, keyboard);
        sb.AppendLine();
    }

    private static void AppendBindingList(StringBuilder sb, InputBinding[] bindings, bool allowMultiline)
    {
        if (bindings.Length == 0)
        {
            sb.Append("[]");
            return;
        }

        if (allowMultiline && ShouldUseMultiline(bindings))
        {
            sb.AppendLine("[");

            for (var i = 0; i < bindings.Length; i++)
            {
                sb.Append("    ");
                AppendBinding(sb, bindings[i]);
                sb.AppendLine(",");
            }

            sb.Append(']');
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

    private static bool ShouldUseMultiline(InputBinding[] bindings)
    {
        if (bindings.Length > 3)
            return true;

        for (var i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];

            if (binding.Kind is InputBindingKind.AxisComposite or InputBindingKind.Vector2Composite || !binding.Processors.IsDefault)
                return true;
        }

        return false;
    }

    private static void AppendBinding(StringBuilder sb, InputBinding binding)
    {
        if (binding.Kind is InputBindingKind.Single or InputBindingKind.Sequence && binding.Processors.IsDefault)
        {
            sb.Append(InputConfigTomlGuide.Quote(binding.FormatToken()));
            return;
        }

        sb.Append("{ ");
        var steps = binding.Steps;

        if (binding.Kind == InputBindingKind.AxisComposite)
        {
            AppendCompositeFields(sb, ["Negative", "Positive"], steps);
        }
        else if (binding.Kind == InputBindingKind.Vector2Composite)
        {
            AppendCompositeFields(sb, ["Up", "Down", "Left", "Right"], steps);
        }
        else sb.Append("Input = ").Append(InputConfigTomlGuide.Quote(binding.FormatToken()));

        var proc = binding.Processors;

        if (MathF.Abs(proc.Scale - 1f) > 0.0001f)
            sb.Append(", Scale = ").Append(InputConfigTomlGuide.FormatFloat(proc.Scale));

        if (proc.Invert)
            sb.Append(", Invert = true");

        if (proc.DeadzoneInner.HasValue)
            sb.Append(", DeadzoneInner = ").Append(InputConfigTomlGuide.FormatFloat(proc.DeadzoneInner.Value));

        if (proc.DeadzoneOuter.HasValue)
            sb.Append(", DeadzoneOuter = ").Append(InputConfigTomlGuide.FormatFloat(proc.DeadzoneOuter.Value));

        if (proc.CurveExponent.HasValue)
            sb.Append(", Curve = ").Append(InputConfigTomlGuide.FormatFloat(proc.CurveExponent.Value));

        if (proc.ModifierMatch.HasValue)
            sb.Append(", Modifiers = ").Append(InputConfigTomlGuide.Quote(proc.ModifierMatch.Value.ToString()));

        sb.Append(" }");
    }

    private static void AppendCompositeFields(StringBuilder sb, ReadOnlySpan<string> names, ReadOnlySpan<InputStep> steps)
    {
        var wrote = false;

        for (var i = 0; i < names.Length && i < steps.Length; i++)
        {
            if (steps[i].IsEmpty)
                continue;

            if (wrote)
                sb.Append(", ");

            sb.Append(names[i]).Append(" = ").Append(InputConfigTomlGuide.Quote(steps[i].FormatToken()));
            wrote = true;
        }
    }

    private static int CompareContextOrder(string a, string b)
    {
        var rankA = GetContextOrderRank(a);
        var rankB = GetContextOrderRank(b);
        return rankA != rankB ? rankA.CompareTo(rankB) : string.CompareOrdinal(a, b);
    }

    private static int GetContextOrderRank(string context) => context switch
    {
        "Menu" => 1,
        "Ui" => 2,
        "Engine" => 3,
        _ => 0,
    };

    private static string GetSectionHeading(string context) => context switch
    {
        "Menu" => "Menu shortcuts",
        "Ui" => "Menu navigation",
        "Engine" => "Display and overlay shortcuts",
        _ => $"{context} controls",
    };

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
                return InputConfigTomlGuide.Quote(key);
        }

        return key;
    }
}
