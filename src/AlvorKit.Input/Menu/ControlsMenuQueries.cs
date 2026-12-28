namespace AlvorKit;

/// <summary>Inspection, modifier-side, layout-detection, and modified-state queries for <see cref="ControlsMenuState"/>.</summary>
internal static class ControlsMenuQueries
{
    internal static bool CanTogglePhysicalChar(InputBinding binding) =>
        binding.Kind == InputBindingKind.Single
        && ((binding.Primary.Source == InputSourceKind.Key && (Keys)binding.Primary.Code is >= Keys.A and <= Keys.Z)
            || (binding.Primary.Source == InputSourceKind.LayoutChar && char.IsAsciiLetter((char)binding.Primary.Code)));

    internal static bool TryGetModifierFamily(
        InputBinding binding, out InputModifierMask family, out InputModifierSide side)
    {
        family = InputModifierMask.None;
        side = InputModifierSide.Either;

        if (binding.Kind != InputBindingKind.Single)
            return false;

        var step = binding.Primary;

        if (step.Source == InputSourceKind.ModifierKey)
        {
            (family, side) = (InputModifierMask)step.Code switch
            {
                InputModifierMask.Control => (InputModifierMask.Control, InputModifierSide.Either),
                InputModifierMask.LeftControl => (InputModifierMask.Control, InputModifierSide.Left),
                InputModifierMask.RightControl => (InputModifierMask.Control, InputModifierSide.Right),
                InputModifierMask.Shift => (InputModifierMask.Shift, InputModifierSide.Either),
                InputModifierMask.LeftShift => (InputModifierMask.Shift, InputModifierSide.Left),
                InputModifierMask.RightShift => (InputModifierMask.Shift, InputModifierSide.Right),
                InputModifierMask.Alt => (InputModifierMask.Alt, InputModifierSide.Either),
                InputModifierMask.LeftAlt => (InputModifierMask.Alt, InputModifierSide.Left),
                InputModifierMask.RightAlt => (InputModifierMask.Alt, InputModifierSide.Right),
                InputModifierMask.Super => (InputModifierMask.Super, InputModifierSide.Either),
                InputModifierMask.LeftSuper => (InputModifierMask.Super, InputModifierSide.Left),
                InputModifierMask.RightSuper => (InputModifierMask.Super, InputModifierSide.Right),
                _ => (InputModifierMask.None, InputModifierSide.Either),
            };
            return family != InputModifierMask.None;
        }

        if (step.Source == InputSourceKind.Key && step.Modifiers == InputModifierMask.None)
        {
            (family, side) = (Keys)step.Code switch
            {
                Keys.LeftControl => (InputModifierMask.Control, InputModifierSide.Left),
                Keys.RightControl => (InputModifierMask.Control, InputModifierSide.Right),
                Keys.LeftShift => (InputModifierMask.Shift, InputModifierSide.Left),
                Keys.RightShift => (InputModifierMask.Shift, InputModifierSide.Right),
                Keys.LeftAlt => (InputModifierMask.Alt, InputModifierSide.Left),
                Keys.RightAlt => (InputModifierMask.Alt, InputModifierSide.Right),
                Keys.LeftSuper => (InputModifierMask.Super, InputModifierSide.Left),
                Keys.RightSuper => (InputModifierMask.Super, InputModifierSide.Right),
                _ => (InputModifierMask.None, InputModifierSide.Either),
            };
            return family != InputModifierMask.None;
        }

        return false;
    }

    internal static bool IsActionModified(InputActions actions, InputActionDefinition def)
    {
        if (HasModifiedOptions(def))
            return true;

        ReadOnlySpan<InputBinding> baseline = def.DefaultBindings;

        if (!actions.ActivePreset.Equals("Default", StringComparison.OrdinalIgnoreCase)
            && actions.Presets.TryGetValue(actions.ActivePreset, out var preset)
            && preset.Bindings.TryGetValue(def.Id, out var presetBindings))
            baseline = presetBindings;

        var current = def.Bindings;

        if (current.Length != baseline.Length)
            return true;

        for (var i = 0; i < current.Length; i++)
        {
            if (!current[i].Equals(baseline[i]))
                return true;
        }

        return false;
    }

    internal static bool HasAdvancedConfig(InputActionDefinition def)
    {
        if (HasModifiedOptions(def))
            return true;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            var b = def.Bindings[i];

            if (!b.Processors.IsDefault || b.Kind == InputBindingKind.Sequence
                || (b.Kind == InputBindingKind.Single && b.Primary.Source == InputSourceKind.LayoutChar))
                return true;
        }

        return false;
    }

    internal static string DetectKeyboardLayout(Keyboard keyboard)
    {
        var q = ProbeKeyChar(keyboard, Keys.Q, 'Q');
        var w = ProbeKeyChar(keyboard, Keys.W, 'W');
        var a = ProbeKeyChar(keyboard, Keys.A, 'A');
        var z = ProbeKeyChar(keyboard, Keys.Z, 'Z');
        var y = ProbeKeyChar(keyboard, Keys.Y, 'Y');

        if (q == 'A' && w == 'Z' && a == 'Q' && z == 'W') return "AZERTY";
        if (q == 'Q' && w == 'W' && y == 'Z' && z == 'Y') return "QWERTZ";
        if (q == '\'' && w == ',' && a == 'A') return "DVORAK";
        if (q == 'Q' && w == 'W' && y == 'J') return "COLEMAK";
        if (q == 'Q' && w == 'W' && a == 'A' && z == 'Z' && y == 'Y') return "QWERTY";
        return $"Custom ({q}{w}{a}{z}{y})";
    }

    internal static bool MatchesSearch(InputPromptFormatter prompts, InputActionDefinition def, string query)
    {
        if (def.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || def.Id.FullName.Contains(query, StringComparison.OrdinalIgnoreCase))
            return true;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (prompts.FormatBinding(def.Bindings[i]).Contains(query, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool HasModifiedOptions(InputActionDefinition def)
    {
        var opt = def.Options;
        var defOpt = def.DefaultOptions;
        return opt.Behavior != defOpt.Behavior
            || MathF.Abs(opt.Sensitivity - defOpt.Sensitivity) > 0.0001f
            || opt.InvertX != defOpt.InvertX
            || opt.InvertY != defOpt.InvertY
            || MathF.Abs(opt.HoldMinSeconds - defOpt.HoldMinSeconds) > 0.0001f;
    }

    private static char ProbeKeyChar(Keyboard keyboard, Keys key, char fallback)
    {
        Span<char> buf = stackalloc char[8];
        return keyboard.TryGetKeyName(key, buf, out var written) && written == 1
            ? char.ToUpperInvariant(buf[0])
            : fallback;
    }
}
