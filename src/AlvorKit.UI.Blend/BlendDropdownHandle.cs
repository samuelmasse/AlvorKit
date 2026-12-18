namespace AlvorKit;

/// <summary>Controls one mounted popup, suppressing background focus traversal and leasing UI input while open.</summary>
public class BlendDropdownHandle
{
    private readonly EntMut panel;
    private readonly UiFocus focus;
    private readonly InputContext uiContext;
    private PopupState state;

    internal EntMut Anchor => state.Anchor;
    internal IReadOnlyList<BlendDropdownItem> Items => state.Items!;
    internal int SelectedIndex => state.SelectedIndex;
    internal int HighlightIndex => state.HighlightIndex;

    /// <summary>Gets whether this popup is open.</summary>
    public bool IsOpen => state.Items != null;

    internal BlendDropdownHandle(EntMut panel, UiFocus focus, InputContext uiContext)
    {
        this.panel = panel;
        this.focus = focus;
        this.uiContext = uiContext;
    }

    /// <summary>Returns whether this popup is open for the supplied field.</summary>
    public bool IsOpenFor(EntMut field) => IsOpen && state.Anchor == field;

    /// <summary>Opens or replaces this popup's options and requests their preparation before the next layout.</summary>
    public void Open(EntMut anchor, IReadOnlyList<BlendDropdownItem> items, int selectedIndex, Action<int> onPick)
    {
        if (!IsOpen)
        {
            state.ContextLease = uiContext.Acquire();
            focus.PushNavigationSuppression();
        }

        state.Anchor = anchor;
        state.Items = items;
        state.OnPick = onPick;
        state.SelectedIndex = selectedIndex;
        state.HighlightIndex = selectedIndex;
        state.OpenedThisUpdate = true;
        panel.Mutate()
            .RefreshCountV(1);
    }

    /// <summary>Closes this popup without choosing an option.</summary>
    public void Close()
    {
        if (IsOpen)
        {
            state.ContextLease.Dispose();
            focus.PopNavigationSuppression();
        }

        state.Anchor = default;
        state.Items = null;
        state.OnPick = null;
    }

    internal bool SkipOpeningUpdate()
    {
        var skip = state.OpenedThisUpdate;
        state.OpenedThisUpdate = false;
        return skip;
    }

    internal void Highlight(int index) => state.HighlightIndex = index;

    internal void MoveHighlight(int direction) =>
        state.HighlightIndex = (state.HighlightIndex + direction + state.Items!.Count) % state.Items.Count;

    internal void Pick(int index)
    {
        var pick = state.OnPick;
        Close();
        pick?.Invoke(index);
    }

    private struct PopupState
    {
        public EntMut Anchor;
        public IReadOnlyList<BlendDropdownItem>? Items;
        public Action<int>? OnPick;
        public InputContextLease ContextLease;
        public int SelectedIndex;
        public int HighlightIndex;
        public bool OpenedThisUpdate;
    }
}
