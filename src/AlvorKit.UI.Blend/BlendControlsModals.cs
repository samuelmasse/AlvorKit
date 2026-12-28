namespace AlvorKit;

/// <summary>Layer 2 Action Modal, Layer 3 Binding Options Modal, and Input Catalog picker for <see cref="BlendControlsMenu"/>.</summary>
internal class BlendControlsModals(BlendUi blend, ControlsMenuState menu, BlendControlsState view)
{
    /// <summary>Mounts the modal layer under <paramref name="overlay"/> and returns its dynamic body container.</summary>
    internal EntMut Mount(EntMut overlay)
    {
        var s = blend.S;
        Node(overlay, out var layer)
            .Mutate(s.ModalLayer)
            .IsFocusScopeV(true)
            .IsDisabledF(() => !view.ActionModal.HasValue || menu.IsCapturing || menu.HasPendingConflict);
        {
            Node(layer, out var panel)
                .Mutate(s.ModalPanel)
                .SizeV((520f, 440f));
            {
                blend.ScrollView.Create(panel, out var viewport, out var body);
                viewport.Mutate().SizeRelativeV((1, 1));
                body.Mutate()
                    .PaddingV((s.Metrics.LooseSpacing, s.Metrics.LooseSpacing, s.Metrics.LooseSpacing, s.Metrics.LooseSpacing))
                    .InnerSpacingV(s.Metrics.CompactSpacing);
                return body;
            }
        }
    }

    /// <summary>Rebuilds the active Layer 2 or Layer 3 modal body when revision or modal state changes.</summary>
    internal void Rebuild(EntMut body)
    {
        NodesClear(body);

        if (!view.ActionModal.HasValue || !menu.Actions.TryGetDefinition(view.ActionModal.Value, out var def))
            return;

        if (view.CatalogOpen)
        {
            BuildCatalogModal(body, def);
            return;
        }

        if (view.BindingModalSlot >= 0 && view.BindingModalSlot < def.Bindings.Length)
        {
            BuildBindingOptionsModal(body, def, view.BindingModalSlot);
            return;
        }

        if (view.ActionAdvancedOpen)
        {
            BuildActionAdvancedModal(body, def);
            return;
        }

        BuildActionModal(body, def);
    }

    private void BuildActionModal(EntMut body, InputActionDefinition def)
    {
        var s = blend.S;
        var id = def.Id;
        var filter = def.Kind is InputActionKind.Axis or InputActionKind.Vector2
            ? view.CaptureFilter | InputCaptureFilter.Analog
            : view.CaptureFilter;

        MountModalHeader(body, def.DisplayName, view.CloseModals);
        Node(body).Mutate(s.MutedLabel).TextV($"Input Type: {menu.GetActionShapeLabel(def)}");

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            var slot = i;
            var binding = def.Bindings[slot];
            Node(body, out var row).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(row).Mutate(s.CellLabel).SizeWeightV(1f).SizeRelativeV((1, 1))
                    .TextV($"{menu.Prompts.FormatBinding(binding)}  ({binding.FormatToken()})");
                Node(row).Mutate(s.Button).TextV("Rebind").OnClickF(() => menu.BeginRebind(id, slot, filter));
                Node(row).Mutate(s.Chip).TextV("Options").OnClickF(() => view.OpenBindingModal(id, slot));
                Node(row).Mutate(s.Chip).TextV("x").OnClickF(() => menu.RemoveBinding(id, slot));
            }
        }

        Node(body, out var addRow).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(addRow).Mutate(s.ActiveButton).TextV("+ Add Binding").OnClickF(() => menu.BeginRebind(id, -1, filter));
            Node(addRow).Mutate(s.Button).TextV("+ Pick Input").OnClickF(() => view.OpenCatalog(id, -1, -1));
        }

        Node(body, out var footer).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(footer).Mutate(s.Button).TextV("Advanced Action Options").OnClickF(() => view.SetActionAdvanced(true));

            if (def.Options.AllowUnbind)
                Node(footer).Mutate(s.Button).TextV("Unbind All").OnClickF(() => menu.ClearBindings(id));

            Node(footer).Mutate(s.Button).TextV("Reset Action").OnClickF(() => menu.ResetAction(id));
        }
    }

    private void BuildActionAdvancedModal(EntMut body, InputActionDefinition def)
    {
        var s = blend.S;
        var id = def.Id;
        var opt = def.Options;

        MountModalHeader(body, $"{def.DisplayName} — Advanced Options", () => view.SetActionAdvanced(false));

        if (def.Kind == InputActionKind.Digital)
        {
            Node(body, out var modeRow).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(modeRow).Mutate(s.Label).TextV("Behavior:");
                Node(modeRow).Mutate(opt.Behavior == InputBehaviorMode.Hold ? s.ActiveButton : s.Button)
                    .TextV("Hold").OnClickF(() => menu.SetActionOptions(id, opt with { Behavior = InputBehaviorMode.Hold }));
                Node(modeRow).Mutate(opt.Behavior == InputBehaviorMode.Toggle ? s.ActiveButton : s.Button)
                    .TextV("Toggle").OnClickF(() => menu.SetActionOptions(id, opt with { Behavior = InputBehaviorMode.Toggle }));
            }

            AddSlider(body, "Hold Duration (s)", 0.05f, 2f, 0.05f, "0.00",
                () => def.Options.HoldMinSeconds,
                v => menu.SetActionOptions(id, def.Options with { HoldMinSeconds = v }));
        }
        else
        {
            AddSlider(body, "Action Sensitivity", 0.1f, 5f, 0.05f, "0.00",
                () => def.Options.Sensitivity,
                v => menu.SetActionOptions(id, def.Options with { Sensitivity = v }));

            blend.Fields.Checkbox(body, "Invert X", () => def.Options.InvertX,
                () => menu.SetActionOptions(id, def.Options with { InvertX = !def.Options.InvertX }));

            if (def.Kind == InputActionKind.Vector2)
            {
                blend.Fields.Checkbox(body, "Invert Y", () => def.Options.InvertY,
                    () => menu.SetActionOptions(id, def.Options with { InvertY = !def.Options.InvertY }));
            }
        }
    }

    private void BuildBindingOptionsModal(EntMut body, InputActionDefinition def, int slot)
    {
        var s = blend.S;
        var id = def.Id;
        var binding = def.Bindings[slot];
        var procs = binding.Processors;

        MountModalHeader(body, $"Binding: {menu.Prompts.FormatBinding(binding)} ({binding.FormatToken()})", view.CloseBindingModal);

        if (menu.CanTogglePhysicalChar(binding))
        {
            var isChar = menu.IsLayoutCharBinding(binding);
            Node(body, out var matchRow).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(matchRow).Mutate(s.Label).TextV("Key Match:");
                Node(matchRow).Mutate(!isChar ? s.ActiveButton : s.Button).TextV("Physical (Key.*)")
                    .OnClickF(() => { if (isChar) menu.ToggleBindingPhysicalChar(id, slot); });
                Node(matchRow).Mutate(isChar ? s.ActiveButton : s.Button).TextV("Printed (Char.*)")
                    .OnClickF(() => { if (!isChar) menu.ToggleBindingPhysicalChar(id, slot); });
            }
        }

        if (menu.CanChangeModifierSide(binding))
        {
            var side = menu.GetModifierSide(binding);
            Node(body, out var sideRow).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(sideRow).Mutate(s.Label).TextV("Modifier Side:");
                Node(sideRow).Mutate(side == InputModifierSide.Either ? s.ActiveButton : s.Button)
                    .TextV("Either").OnClickF(() => menu.SetBindingModifierSide(id, slot, InputModifierSide.Either));
                Node(sideRow).Mutate(side == InputModifierSide.Left ? s.ActiveButton : s.Button)
                    .TextV("Left").OnClickF(() => menu.SetBindingModifierSide(id, slot, InputModifierSide.Left));
                Node(sideRow).Mutate(side == InputModifierSide.Right ? s.ActiveButton : s.Button)
                    .TextV("Right").OnClickF(() => menu.SetBindingModifierSide(id, slot, InputModifierSide.Right));
            }
        }

        if (!binding.IsGamepad)
        {
            Node(body, out var modRow).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(modRow).Mutate(s.Label).TextV("Modifiers:");
                Node(modRow).Mutate(!procs.ModifierMatch.HasValue ? s.ActiveButton : s.Button).TextV("Inherit")
                    .OnClickF(() => menu.SetBindingProcessors(id, slot, procs with { ModifierMatch = null }));
                Node(modRow).Mutate(procs.ModifierMatch == InputModifierMatch.Exact ? s.ActiveButton : s.Button).TextV("Exact")
                    .OnClickF(() => menu.SetBindingProcessors(id, slot, procs with { ModifierMatch = InputModifierMatch.Exact }));
                Node(modRow).Mutate(procs.ModifierMatch == InputModifierMatch.Permissive ? s.ActiveButton : s.Button).TextV("Permissive")
                    .OnClickF(() => menu.SetBindingProcessors(id, slot, procs with { ModifierMatch = InputModifierMatch.Permissive }));
            }
        }

        if (binding.Kind is InputBindingKind.Single or InputBindingKind.Sequence && def.Kind == InputActionKind.Digital)
            BuildSequenceEditor(body, id, slot, binding);

        if (def.Kind is InputActionKind.Axis or InputActionKind.Vector2 || binding.Primary.Source is InputSourceKind.GamepadAxis)
            BuildAnalogProcessors(body, id, slot, procs);

        Node(body, out var actRow).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(actRow).Mutate(s.Button).TextV("Input Catalog").OnClickF(() => view.OpenCatalog(id, slot, -1));
            Node(actRow).Mutate(s.ActiveButton).TextV("Done").OnClickF(view.CloseBindingModal);
        }
    }

    private void BuildSequenceEditor(EntMut body, InputActionId id, int slot, InputBinding binding)
    {
        var s = blend.S;
        var glyph = menu.Actions.Devices.ResolveGlyphStyle(menu.Actions.Settings.Gamepad.GlyphPreference);
        Node(body, out var row).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(row).Mutate(s.Label).TextV("Sequence:");

            for (var i = 0; i < binding.Steps.Length; i++)
            {
                var stepIndex = i;
                Node(row).Mutate(s.ReadoutChip).TextV(menu.Prompts.FormatStep(binding.Steps[stepIndex], glyph));

                if (binding.Kind == InputBindingKind.Sequence)
                    Node(row).Mutate(s.Chip).TextV("x").OnClickF(() => menu.RemoveSequenceStep(id, slot, stepIndex));
            }

            Node(row).Mutate(s.Chip).TextV("+ Add Next Step")
                .OnClickF(() => menu.BeginSequenceStepCapture(id, slot, view.CaptureFilter));
        }
    }

    private void BuildAnalogProcessors(EntMut body, InputActionId id, int slot, InputBindingProcessors procs)
    {
        AddSlider(body, "Scale", 0.1f, 5f, 0.05f, "0.00", () => procs.Scale,
            v => menu.SetBindingProcessors(id, slot, procs with { Scale = v }));

        blend.Fields.Checkbox(body, "Invert Binding", () => procs.Invert,
            () => menu.SetBindingProcessors(id, slot, procs with { Invert = !procs.Invert }));

        AddSlider(body, "Inner Deadzone (0 = Inherit)", 0f, 0.6f, 0.01f, "0.00", () => procs.DeadzoneInner ?? 0f,
            v => menu.SetBindingProcessors(id, slot, procs with { DeadzoneInner = v <= 0.001f ? null : v }));

        AddSlider(body, "Outer Deadzone (1 = Inherit)", 0.4f, 1f, 0.01f, "0.00", () => procs.DeadzoneOuter ?? 1f,
            v => menu.SetBindingProcessors(id, slot, procs with { DeadzoneOuter = v >= 0.999f ? null : v }));

        AddSlider(body, "Curve Exponent (0 = Inherit)", 0f, 4f, 0.1f, "0.00", () => procs.CurveExponent ?? 0f,
            v => menu.SetBindingProcessors(id, slot, procs with { CurveExponent = v < 0.5f ? null : v }));
    }

    private void BuildCatalogModal(EntMut body, InputActionDefinition def)
    {
        var s = blend.S;
        MountModalHeader(body, $"Pick Input — {def.DisplayName}", view.CloseCatalog);
        var entries = view.CatalogTargetStep >= 0
            ? InputBindingCatalog.GetStepEntries(view.IsController)
            : InputBindingCatalog.GetEntries(view.IsController, def.Kind);
        var lastCat = string.Empty;

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];

            if (!entry.Category.Equals(lastCat, StringComparison.Ordinal))
            {
                lastCat = entry.Category;
                Node(body).Mutate(s.MutedLabel).TextV(lastCat);
            }

            Node(body)
                .Mutate(s.Button)
                .SizeRelativeV((1, 0))
                .TextV($"{entry.Label}   [{entry.Token}]")
                .OnClickF(() =>
                {
                    menu.ApplyBindingDirect(def.Id, view.CatalogTargetSlot, view.CatalogTargetStep, entry.Binding);
                    view.CloseCatalog();
                });
        }
    }

    private void MountModalHeader(EntMut body, string title, Action onBack)
    {
        var s = blend.S;
        Node(body, out var row).Mutate(s.HorizontalRow).InnerSpacingV(s.Metrics.CompactSpacing);
        {
            Node(row).Mutate(s.EmphasisCellLabel).SizeWeightV(1f).SizeRelativeV((1, 1)).TextV(title);
            Node(row).Mutate(s.Button).TextV("Back").OnClickF(onBack);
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
}
