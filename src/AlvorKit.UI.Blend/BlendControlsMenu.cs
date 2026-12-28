namespace AlvorKit;

/// <summary>Composable Blend controls rebinding panel backed by <see cref="ControlsMenuState"/>.</summary>
public class BlendControlsMenu(BlendUi blend, ControlsMenuState menu)
{
    private readonly BlendControlsCaptureModal captureModal = new(blend, menu);

    /// <summary>Mounts separated KBM/Controller tabs, 3-layer options modals, tuning settings, and capture modal.</summary>
    public void Mount(EntMut parent, EntMut overlay)
    {
        var s = blend.S;
        var view = new BlendControlsState();
        view.Initialize(menu.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad);
        var rowsBuilder = new BlendControlsRowsBuilder(blend, menu, view);
        var settingsView = new BlendControlsSettingsView(blend, menu, view);
        var modals = new BlendControlsModals(blend, menu, view);
        var popup = blend.Dropdown.Create(overlay);
        var modalBody = modals.Mount(overlay);
        captureModal.Mount(overlay, () =>
        {
            var action = menu.PendingAction;
            var slot = menu.PendingSlot;
            var step = menu.PendingCompositeStep;
            menu.CancelRebind();
            view.OpenCatalog(action, slot, step);
        });

        var lastRevision = -1L;
        var lastViewRev = -1;
        var lastCategory = string.Empty;
        var lastSearch = string.Empty;
        var lastOnlyModified = false;
        EntMut headerRow = default;
        EntMut toolbarRow = default;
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
                    || lastViewRev != view.Revision
                    || lastCategory != menu.SelectedCategory
                    || lastSearch != menu.SearchText
                    || lastOnlyModified != menu.OnlyModified)
                {
                    lastRevision = menu.Actions.Revision;
                    lastViewRev = view.Revision;
                    lastCategory = menu.SelectedCategory;
                    lastSearch = menu.SearchText;
                    lastOnlyModified = menu.OnlyModified;
                    menu.Refresh();
                    RebuildHeader(headerRow, view);
                    RebuildToolbarVisibility(toolbarRow, categoryRow, view);
                    RebuildCategories(categoryRow);

                    if (view.ActiveTab == 0) rowsBuilder.Rebuild(listContent);
                    else if (view.ActiveTab == 1) settingsView.RebuildSettings(listContent, popup);
                    else settingsView.RebuildPlayers(listContent, popup);

                    modals.Rebuild(modalBody);
                }
            });
        {
            menu.Refresh();
            Node(root, out headerRow)
                .Mutate(s.HorizontalRow).SizeWeightTypeV(SizeWeightType.Self).SizeV((0, s.Metrics.ButtonHeight))
                .InnerSpacingV(s.Metrics.CompactSpacing);
            MountBindingsToolbar(root, popup, out toolbarRow, out categoryRow);
            blend.ScrollView.Create(root, out var viewport, out listContent);
            viewport.Mutate().SizeWeightV(1f);
            listContent.Mutate().InnerSpacingV(s.Metrics.CompactSpacing).PaddingV((0f, 0f, 12f, 0f));
        }
    }

    private void RebuildHeader(EntMut headerRow, BlendControlsState view)
    {
        NodesClear(headerRow);
        var s = blend.S;
        Node(headerRow)
            .Mutate(view.ActiveTab == 0 ? s.ActiveButton : s.Button)
            .SizeWeightTypeV(SizeWeightType.Self)
            .TextV(view.IsController ? "Buttons & Sticks" : "Keybindings")
            .OnClickF(() => view.SetTab(0));

        Node(headerRow)
            .Mutate(view.ActiveTab == 1 ? s.ActiveButton : s.Button)
            .SizeWeightTypeV(SizeWeightType.Self)
            .TextV("Settings")
            .OnClickF(() => view.SetTab(1));

        if (menu.Actions.PlayerCount > 1)
        {
            Node(headerRow)
                .Mutate(view.ActiveTab == 2 ? s.ActiveButton : s.Button)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextV("Players")
                .OnClickF(() => view.SetTab(2));
        }

        Node(headerRow).SizeWeightV(1f).SizeRelativeV((1, 0));

        Node(headerRow)
            .Mutate(s.Button)
            .SizeWeightTypeV(SizeWeightType.Self)
            .TextV(view.IsController ? "Keyboard & Mouse" : "Controller")
            .TooltipV("Switch manually between Keyboard & Mouse and Controller screens.")
            .OnClickF(() => view.SetDeviceScreen(!view.IsController));

        Node(headerRow)
            .Mutate(s.Button)
            .SizeWeightTypeV(SizeWeightType.Self)
            .TextV("Reset All")
            .OnClickF(menu.ResetAll);
    }

    private void MountBindingsToolbar(
        EntMut root, BlendDropdownHandle popup, out EntMut toolbar, out EntMut categoryRow)
    {
        var s = blend.S;
        Node(root, out toolbar)
            .Mutate(s.HorizontalRow).SizeWeightTypeV(SizeWeightType.Self).SizeV((0, s.Metrics.ButtonHeight))
            .InnerSpacingV(s.Metrics.CompactSpacing);
        {
            var search = blend.Fields.TextField(toolbar, new()
            {
                Placeholder = "Search action or key...",
                Get = () => menu.SearchText,
                Set = value => menu.SearchText = value,
                OnChanged = value => menu.SearchText = value,
                RevertOnEscape = true
            });
            search.Mutate().SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((0, 0)).SizeV((240f, s.Metrics.FieldHeight));

            if (menu.Categories.Count > 6)
                MountCategoryPicker(toolbar, popup);

            Node(toolbar)
                .Mutate(s.Chip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextF(() => menu.OnlyModified ? "* Modified (On)" : "Modified")
                .OnClickF(() => menu.OnlyModified = !menu.OnlyModified);

            if (menu.Actions.Presets.Count > 0)
                MountPresetPicker(toolbar, popup);

            Node(toolbar)
                .Mutate(s.Button)
                .SizeWeightTypeV(SizeWeightType.Self)
                .TextV("Reset Category")
                .IsDisabledF(() => menu.SelectedCategory.Length == 0)
                .OnClickF(() => menu.ResetCategory(menu.SelectedCategory));
        }

        Node(root, out categoryRow)
            .Mutate(s.HorizontalRow).SizeWeightTypeV(SizeWeightType.Self).SizeV((0, s.Metrics.ButtonHeight))
            .InnerSpacingV(s.Metrics.CompactSpacing);
    }

    private void RebuildToolbarVisibility(EntMut toolbar, EntMut categoryRow, BlendControlsState view)
    {
        var hidden = view.ActiveTab != 0;
        toolbar.Mutate().IsDisabledV(hidden);
        categoryRow.Mutate().IsDisabledV(hidden || menu.Categories.Count > 6);
    }

    private void MountCategoryPicker(EntMut toolbar, BlendDropdownHandle popup)
    {
        var values = new List<string> { string.Empty };
        var items = new List<BlendDropdownItem> { new("Category: All") };

        for (var i = 0; i < menu.Categories.Count; i++)
        {
            values.Add(menu.Categories[i]);
            items.Add(new(menu.Categories[i]));
        }

        var picker = blend.Fields.DropdownField(
            toolbar, popup, "Category", items,
            () => Math.Max(0, values.FindIndex(v => v.Equals(menu.SelectedCategory, StringComparison.OrdinalIgnoreCase))),
            index => menu.SelectedCategory = values[index]);
        picker.Mutate().SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((0, 0)).SizeV((185f, blend.S.Metrics.FieldHeight));
    }

    private void MountPresetPicker(EntMut toolbar, BlendDropdownHandle popup)
    {
        var names = new List<string> { "Default" };
        var items = new List<BlendDropdownItem> { new("Default") };

        foreach (var preset in menu.Actions.Presets.Values)
        {
            names.Add(preset.Name);
            items.Add(new(preset.DisplayName));
        }

        var picker = blend.Fields.DropdownField(
            toolbar, popup, "Preset", items,
            () => Math.Max(0, names.FindIndex(n => n.Equals(menu.Actions.ActivePreset, StringComparison.OrdinalIgnoreCase))),
            index => menu.SelectPreset(names[index]));
        picker.Mutate().SizeRelativeV((0, 0)).SizeV((170f, blend.S.Metrics.FieldHeight));
    }

    private void RebuildCategories(EntMut categoryRow)
    {
        NodesClear(categoryRow);

        if (menu.Categories.Count > 6)
            return;

        MountCategoryTab(categoryRow, string.Empty, "All");

        for (var i = 0; i < menu.Categories.Count; i++)
            MountCategoryTab(categoryRow, menu.Categories[i], menu.Categories[i]);
    }

    private void MountCategoryTab(EntMut parent, string value, string label)
    {
        var active = menu.SelectedCategory.Equals(value, StringComparison.OrdinalIgnoreCase);
        Node(parent)
            .Mutate(active ? blend.S.ActiveButton : blend.S.Button)
            .SizeWeightTypeV(SizeWeightType.Self)
            .TextV(label)
            .OnClickF(() => menu.SelectedCategory = value);
    }
}
