namespace AlvorKit;

/// <summary>Per-mount interactive navigation and modal state for <see cref="BlendControlsMenu"/>.</summary>
internal class BlendControlsState
{
    private readonly HashSet<InputActionId> expanded = [];
    private ViewState state;

    /// <summary>Gets whether the Controller screen is active (never auto-switched after initial open).</summary>
    internal bool IsController => state.IsController;
    /// <summary>Gets the active top tab (0 = Bindings, 1 = Settings, 2 = Players).</summary>
    internal int ActiveTab => state.ActiveTab;
    /// <summary>Gets whether the Layer 2 Advanced Settings view is open inside the Settings tab.</summary>
    internal bool AdvancedSettingsOpen => state.AdvancedSettingsOpen;
    /// <summary>Gets the action open in the Layer 2 Action Modal, if any.</summary>
    internal InputActionId? ActionModal => state.ActionModal;
    /// <summary>Gets whether Layer 2 Advanced Action Options is open inside the Action Modal.</summary>
    internal bool ActionAdvancedOpen => state.ActionAdvancedOpen;
    /// <summary>Gets the binding index open in the Layer 3 Binding Options Modal, or -1 when closed.</summary>
    internal int BindingModalSlot => state.BindingModalSlot;
    /// <summary>Gets whether the Input Catalog picker modal is open.</summary>
    internal bool CatalogOpen => state.CatalogOpen;
    /// <summary>Gets the target binding slot for the open Input Catalog picker (-1 appends).</summary>
    internal int CatalogTargetSlot => state.CatalogSlot;
    /// <summary>Gets the target composite step for the open Input Catalog picker (-1 for whole binding).</summary>
    internal int CatalogTargetStep => state.CatalogStep;
    /// <summary>Gets the active capture filter for the current device screen.</summary>
    internal InputCaptureFilter CaptureFilter =>
        state.IsController ? InputCaptureFilter.GamepadAll : InputCaptureFilter.KeyboardMouse;
    /// <summary>Gets a monotonically increasing revision incremented on local UI state transitions.</summary>
    internal int Revision => state.Revision;

    /// <summary>Initializes the starting device screen once from the active hardware device without auto-flipping later.</summary>
    internal void Initialize(bool startOnController)
    {
        state = new()
        {
            IsController = startOnController,
            BindingModalSlot = -1,
            CatalogSlot = -1,
            CatalogStep = -1,
            Revision = 1
        };
    }

    internal void SetDeviceScreen(bool controller)
    {
        if (state.IsController == controller)
            return;

        state.IsController = controller;
        state.AdvancedSettingsOpen = false;
        CloseModals();
        state.Revision++;
    }

    internal void SetTab(int tab)
    {
        if (state.ActiveTab == tab && !state.AdvancedSettingsOpen)
            return;

        state.ActiveTab = tab;
        state.AdvancedSettingsOpen = false;
        state.Revision++;
    }

    internal void SetAdvancedSettings(bool open)
    {
        if (state.AdvancedSettingsOpen == open)
            return;

        state.AdvancedSettingsOpen = open;
        state.Revision++;
    }

    internal bool IsExpanded(InputActionId id) => expanded.Contains(id);

    internal void ToggleExpanded(InputActionId id)
    {
        if (!expanded.Add(id))
            expanded.Remove(id);

        state.Revision++;
    }

    internal void OpenActionModal(InputActionId id)
    {
        state.ActionModal = id;
        state.ActionAdvancedOpen = false;
        state.BindingModalSlot = -1;
        state.CatalogOpen = false;
        state.Revision++;
    }

    internal void SetActionAdvanced(bool open)
    {
        state.ActionAdvancedOpen = open;
        state.Revision++;
    }

    internal void OpenBindingModal(InputActionId id, int slot)
    {
        state.ActionModal = id;
        state.ActionAdvancedOpen = false;
        state.BindingModalSlot = slot;
        state.CatalogOpen = false;
        state.Revision++;
    }

    internal void CloseBindingModal()
    {
        state.BindingModalSlot = -1;
        state.CatalogOpen = false;
        state.Revision++;
    }

    internal void OpenCatalog(InputActionId id, int slot, int step)
    {
        state.ActionModal = id;
        state.CatalogOpen = true;
        state.CatalogSlot = slot;
        state.CatalogStep = step;
        state.Revision++;
    }

    internal void CloseCatalog()
    {
        state.CatalogOpen = false;
        state.Revision++;
    }

    internal void CloseModals()
    {
        state.ActionModal = null;
        state.ActionAdvancedOpen = false;
        state.BindingModalSlot = -1;
        state.CatalogOpen = false;
        state.Revision++;
    }

    private struct ViewState
    {
        public bool IsController;
        public int ActiveTab;
        public bool AdvancedSettingsOpen;
        public InputActionId? ActionModal;
        public bool ActionAdvancedOpen;
        public int BindingModalSlot;
        public bool CatalogOpen;
        public int CatalogSlot;
        public int CatalogStep;
        public int Revision;
    }
}
