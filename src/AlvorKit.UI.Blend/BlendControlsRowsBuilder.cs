namespace AlvorKit;

/// <summary>Builds device-pure action rows, expandable composite sub-rows, and dynamic chips for <see cref="BlendControlsMenu"/>.</summary>
internal class BlendControlsRowsBuilder(BlendUi blend, ControlsMenuState menu, BlendControlsState view)
{
    /// <summary>Populates <paramref name="content"/> with rows matching the active device screen and filters.</summary>
    internal void Rebuild(EntMut content)
    {
        NodesClear(content);
        var visible = menu.VisibleActions;

        for (var i = 0; i < visible.Count; i++)
        {
            var def = visible[i];

            if (!MatchesDevice(def, view.IsController))
                continue;

            MountActionRow(content, def);

            if (IsExpandableComposite(def) && view.IsExpanded(def.Id))
                MountCompositeSubRows(content, def);
        }
    }

    /// <summary>Determines whether <paramref name="def"/> belongs on the KBM or Controller screen.</summary>
    internal static bool MatchesDevice(InputActionDefinition def, bool controller)
    {
        if (def.DefaultBindings.IsEmpty)
            return true;

        var hasMatch = false;
        var hasOther = false;

        for (var i = 0; i < def.DefaultBindings.Length; i++)
        {
            if (def.DefaultBindings[i].IsGamepad == controller) hasMatch = true;
            else hasOther = true;
        }

        if (hasMatch)
            return true;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad == controller)
                return true;
        }

        return !hasOther;
    }

    private void MountActionRow(EntMut content, InputActionDefinition def)
    {
        var s = blend.S;
        var id = def.Id;
        var expandable = IsExpandableComposite(def);
        var isModified = menu.IsActionModified(id);
        var hasAdv = menu.HasAdvancedConfig(id);

        Node(content, out var row)
            .Mutate(s.HorizontalRow)
            .SizeV((0, s.Metrics.ButtonHeight + 6f))
            .InnerSpacingV(s.Metrics.CompactSpacing);
        {
            if (expandable)
            {
                Node(row)
                    .Mutate(s.Chip)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV(view.IsExpanded(id) ? "v" : ">")
                    .OnClickF(() => view.ToggleExpanded(id));
            }

            Node(row)
                .Mutate(isModified ? s.EmphasisCellLabel : s.CellLabel)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((0, 1))
                .SizeV((expandable ? 196f : 226f, 0))
                .TextV(def.DisplayName);

            MountBindingChips(row, def);

            Node(row)
                .SizeWeightV(1f)
                .SizeRelativeV((1, 0));

            if (isModified)
            {
                Node(row)
                    .Mutate(s.Chip)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("Reset")
                    .TooltipV("Restore this action to default bindings.")
                    .OnClickF(() => menu.ResetAction(id));
            }

            Node(row)
                .Mutate(hasAdv ? s.ActiveButton : s.Chip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextV("Options")
                .TooltipV("Open binding options, hold/toggle, sensitivity, and input catalog.")
                .OnClickF(() => view.OpenActionModal(id));
        }
    }

    private void MountBindingChips(EntMut row, InputActionDefinition def)
    {
        var s = blend.S;
        var id = def.Id;
        var filter = BuildCaptureFilter(def);
        var count = 0;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad != view.IsController)
                continue;

            var slot = i;
            var label = menu.Prompts.FormatBinding(def.Bindings[slot]);
            count++;

            Node(row)
                .Mutate(s.Button)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextV(label)
                .TooltipV("Left-click to rebind. Right-click for binding options.")
                .OnClickF(() => menu.BeginRebind(id, slot, filter))
                .OnSecondaryClickF(() => view.OpenBindingModal(id, slot));

            Node(row)
                .Mutate(s.Chip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextV("x")
                .TooltipV("Remove this binding.")
                .OnClickF(() => menu.RemoveBinding(id, slot));
        }

        if (count == 0)
        {
            Node(row)
                .Mutate(s.ReadoutChip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextV("Unbound");
        }

        Node(row)
            .Mutate(s.Chip)
            .SizeWeightTypeV(SizeWeightType.Self)
            .TextV("+")
            .TooltipV("Add another binding for this action.")
            .OnClickF(() => menu.BeginRebind(id, -1, filter));
    }

    private void MountCompositeSubRows(EntMut content, InputActionDefinition def)
    {
        var s = blend.S;
        var id = def.Id;
        var stepCount = def.Kind == InputActionKind.Axis ? 2 : 4;
        var expectedKind = def.Kind == InputActionKind.Axis ? InputBindingKind.AxisComposite : InputBindingKind.Vector2Composite;

        for (var step = 0; step < stepCount; step++)
        {
            var stepIndex = step;
            var stepLabel = menu.GetCompositeStepLabel(def, stepIndex);
            var firstEmptySlot = FindFirstCompositeWithoutStep(def, expectedKind, stepIndex);

            Node(content, out var subRow)
                .Mutate(s.HorizontalRow)
                .SizeV((0, s.Metrics.ButtonHeight + 2f))
                .PaddingV((28f, 0, 0, 0))
                .InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(subRow)
                    .Mutate(s.MutedCellLabel)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((0, 1))
                    .SizeV((198f, 0))
                    .TextV(stepLabel);

                for (var b = 0; b < def.Bindings.Length; b++)
                {
                    var binding = def.Bindings[b];

                    if (binding.Kind != expectedKind || binding.IsGamepad != view.IsController)
                        continue;

                    if (stepIndex >= binding.Steps.Length || binding.Steps[stepIndex].IsEmpty)
                        continue;

                    var slot = b;
                    var glyph = menu.Actions.Devices.ResolveGlyphStyle(menu.Actions.Settings.Gamepad.GlyphPreference);
                    var keyLabel = menu.Prompts.FormatStep(binding.Steps[stepIndex], glyph);

                    Node(subRow)
                        .Mutate(s.Button)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .TextV(keyLabel)
                        .OnClickF(() => menu.BeginRebindCompositeStep(id, slot, stepIndex, view.CaptureFilter));

                    Node(subRow)
                        .Mutate(s.Chip)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .TextV("x")
                        .OnClickF(() => menu.ClearCompositeStep(id, slot, stepIndex));
                }

                Node(subRow)
                    .Mutate(s.Chip)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("+")
                    .TooltipV($"Bind a key for {stepLabel}.")
                    .OnClickF(() => menu.BeginRebindCompositeStep(id, firstEmptySlot, stepIndex, view.CaptureFilter));
            }
        }
    }

    private InputCaptureFilter BuildCaptureFilter(InputActionDefinition def) =>
        def.Kind is InputActionKind.Axis or InputActionKind.Vector2
            ? view.CaptureFilter | InputCaptureFilter.Analog
            : view.CaptureFilter;

    private bool IsExpandableComposite(InputActionDefinition def) =>
        def.Kind == InputActionKind.Axis
        || (def.Kind == InputActionKind.Vector2 && def.Options.Vector2Mode != InputVector2Mode.Delta);

    private int FindFirstCompositeWithoutStep(InputActionDefinition def, InputBindingKind expectedKind, int stepIndex)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            var b = def.Bindings[i];

            if (b.Kind == expectedKind && b.IsGamepad == view.IsController
                && stepIndex < b.Steps.Length && b.Steps[stepIndex].IsEmpty)
                return i;
        }

        return -1;
    }
}
