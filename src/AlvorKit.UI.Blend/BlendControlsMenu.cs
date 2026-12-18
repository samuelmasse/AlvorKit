namespace AlvorKit;

/// <summary>Composable Blend controls rebinding panel backed by <see cref="ControlsMenuState"/>.</summary>
public class BlendControlsMenu(BlendUi blend, ControlsMenuState menu)
{
    private static readonly BlendDropdownItem[] GlyphItems =
    [
        new("Auto"),
        new("Xbox"),
        new("PlayStation"),
        new("Nintendo"),
        new("Generic")
    ];

    private readonly BlendControlsCaptureModal captureModal = new(blend, menu);

    /// <summary>Mounts category tabs, search, scrollable binding rows, sensitivity settings, and capture modal.</summary>
    public void Mount(EntMut parent, EntMut overlay)
    {
        var s = blend.S;
        var popup = blend.Dropdown.Create(overlay);
        captureModal.Mount(overlay);

        var lastRevision = -1L;
        var lastCategory = string.Empty;
        var lastSearch = string.Empty;
        EntMut categoryRow = default;
        EntMut listContent = default;

        Node(parent, out var root)
            .Mutate(s.PanelFillList)
            .InnerSpacingV(s.Metrics.CompactSpacing)
            .PaddingV((s.Metrics.LooseSpacing, s.Metrics.LooseSpacing, s.Metrics.LooseSpacing, s.Metrics.LooseSpacing))
            .OnUpdateF(() =>
            {
                menu.Update();

                if (lastRevision != menu.Actions.Revision
                    || lastCategory != menu.SelectedCategory
                    || lastSearch != menu.SearchText)
                {
                    lastRevision = menu.Actions.Revision;
                    lastCategory = menu.SelectedCategory;
                    lastSearch = menu.SearchText;
                    menu.Refresh();
                    RebuildCategories(categoryRow);
                    RebuildRows(listContent);
                }
            });
        {
            MountHeader(root, popup, out categoryRow);
            blend.ScrollView.Create(root, out var viewport, out listContent);
            viewport.Mutate().SizeWeightV(1f);
            listContent.Mutate().InnerSpacingV(s.Metrics.CompactSpacing);
            MountTuningFooter(root, popup);
        }
    }

    private void MountHeader(EntMut root, BlendDropdownHandle popup, out EntMut categoryRow)
    {
        var s = blend.S;
        Node(root, out var toolbar)
            .Mutate(s.HorizontalRow).SizeWeightTypeV(SizeWeightType.Self).SizeV((0, s.Metrics.ButtonHeight))
            .InnerSpacingV(s.Metrics.CompactSpacing);
        {
            var search = blend.Fields.TextField(toolbar, new()
            {
                Placeholder = "Search actions...",
                Get = () => menu.SearchText,
                Set = value => menu.SearchText = value,
                OnChanged = value => menu.SearchText = value,
                RevertOnEscape = true
            });
            search.Mutate().SizeRelativeV((0, 0)).SizeV((200f, s.Metrics.FieldHeight));

            if (menu.Actions.Presets.Count > 0)
                MountPresetPicker(toolbar, popup);

            Node(toolbar)
                .Mutate(s.Button)
                .TextV("Reset Category")
                .IsDisabledF(() => menu.SelectedCategory.Length == 0)
                .OnClickF(() => menu.ResetCategory(menu.SelectedCategory));

            Node(toolbar)
                .Mutate(s.Button)
                .TextV("Reset All")
                .OnClickF(menu.ResetAll);
        }

        Node(root, out categoryRow)
            .Mutate(s.HorizontalRow).SizeWeightTypeV(SizeWeightType.Self).SizeV((0, s.Metrics.ButtonHeight))
            .InnerSpacingV(s.Metrics.CompactSpacing);
    }

    private void MountPresetPicker(EntMut toolbar, BlendDropdownHandle popup)
    {
        var names = new List<string> { "default" };
        var items = new List<BlendDropdownItem> { new("Default") };

        foreach (var preset in menu.Actions.Presets.Values)
        {
            names.Add(preset.Name);
            items.Add(new(preset.DisplayName));
        }

        var picker = blend.Fields.DropdownField(
            toolbar,
            popup,
            "Preset",
            items,
            () => Math.Max(0, names.FindIndex(n => n.Equals(menu.Actions.ActivePreset, StringComparison.OrdinalIgnoreCase))),
            index => menu.SelectPreset(names[index]));
        picker.Mutate().SizeRelativeV((0, 0)).SizeV((170f, blend.S.Metrics.FieldHeight));
    }

    private void RebuildCategories(EntMut categoryRow)
    {
        NodesClear(categoryRow);
        MountCategoryTab(categoryRow, string.Empty, "All");

        for (var i = 0; i < menu.Categories.Count; i++)
        {
            var cat = menu.Categories[i];
            MountCategoryTab(categoryRow, cat, cat);
        }
    }

    private void MountCategoryTab(EntMut parent, string value, string label)
    {
        var active = menu.SelectedCategory.Equals(value, StringComparison.OrdinalIgnoreCase);
        Node(parent)
            .Mutate(active ? blend.S.ActiveButton : blend.S.Button)
            .TextV(label)
            .OnClickF(() => menu.SelectedCategory = value);
    }

    private void RebuildRows(EntMut content)
    {
        NodesClear(content);
        var s = blend.S;
        var visible = menu.VisibleActions;

        for (var i = 0; i < visible.Count; i++)
        {
            var def = visible[i];
            var id = def.Id;
            Node(content, out var row)
                .Mutate(s.HorizontalRow)
                .SizeV((0, s.Metrics.ButtonHeight + 4f))
                .InnerSpacingV(s.Metrics.CompactSpacing);
            {
                Node(row)
                    .Mutate(s.CellLabel)
                    .SizeRelativeV((0, 1))
                    .SizeV((180f, 0))
                    .TextV(def.DisplayName);

                MountBindingSlot(row, def, 0);
                MountBindingSlot(row, def, 1);

                if (def.Kind == InputActionKind.Digital)
                {
                    Node(row)
                        .Mutate(s.Chip)
                        .TextV(def.Options.Behavior == InputBehaviorMode.Toggle ? "Toggle" : "Hold")
                        .OnClickF(() => menu.ToggleBehavior(id));
                }

                if (def.Options.AllowUnbind && def.Bindings.Length > 0)
                {
                    Node(row)
                        .Mutate(s.Chip)
                        .TextV("Clear")
                        .OnClickF(() => menu.ClearBindings(id));
                }

                Node(row)
                    .Mutate(s.Chip)
                    .TextV("Reset")
                    .OnClickF(() => menu.ResetAction(id));
            }
        }
    }

    private void MountBindingSlot(EntMut row, InputActionDefinition def, int slotIndex)
    {
        var hasBinding = slotIndex < def.Bindings.Length;
        var label = hasBinding ? menu.Prompts.FormatBinding(def.Bindings[slotIndex]) : (slotIndex == 0 ? "Unbound" : "+ Add");
        var id = def.Id;
        var targetSlot = hasBinding ? slotIndex : -1;
        Node(row)
            .Mutate(blend.S.Button)
            .TextV(label)
            .OnClickF(() => menu.BeginRebind(id, targetSlot, InputCaptureFilter.All));
    }

    private void MountTuningFooter(EntMut root, BlendDropdownHandle popup)
    {
        var s = blend.S;
        Node(root, out var footer)
            .Mutate(s.HorizontalRow).SizeWeightTypeV(SizeWeightType.Self).SizeV((0, s.Metrics.FieldHeight))
            .InnerSpacingV(s.Metrics.LooseSpacing);
        {
            var mouseSens = blend.Fields.SliderField(footer, new()
            {
                Label = "Mouse Sens",
                Get = () => menu.Actions.Settings.Mouse.Sensitivity.X,
                Set = v => menu.Actions.Settings = menu.Actions.Settings with
                {
                    Mouse = menu.Actions.Settings.Mouse with { Sensitivity = (v, v) }
                },
                Min = 0.1f,
                Max = 4f,
                Step = 0.05f,
                Format = "0.00"
            });
            mouseSens.Mutate().SizeRelativeV((0, 0)).SizeV((160f, s.Metrics.FieldHeight));

            var invertY = blend.Fields.Checkbox(
                footer,
                "Invert Mouse Y",
                () => menu.Actions.Settings.Mouse.InvertY,
                () => menu.Actions.Settings = menu.Actions.Settings with
                {
                    Mouse = menu.Actions.Settings.Mouse with { InvertY = !menu.Actions.Settings.Mouse.InvertY }
                });
            invertY.Mutate().SizeRelativeV((0, 0)).SizeV((130f, s.Metrics.FieldHeight));

            var glyphs = blend.Fields.DropdownField(
                footer,
                popup,
                "Glyphs",
                GlyphItems,
                () => (int)menu.Actions.Settings.Gamepad.GlyphPreference,
                idx => menu.Actions.Settings = menu.Actions.Settings with
                {
                    Gamepad = menu.Actions.Settings.Gamepad with { GlyphPreference = (InputGlyphPreference)idx }
                });
            glyphs.Mutate().SizeRelativeV((0, 0)).SizeV((170f, s.Metrics.FieldHeight));
        }
    }
}
