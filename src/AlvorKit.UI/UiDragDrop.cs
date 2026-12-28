namespace AlvorKit;

/// <summary>
/// Typed drag-and-drop coordinator supporting press-drag-release, click-pickup/click-drop,
/// click-through overlay ghosts, nested drop-target parent walks, and Escape cancellation.
/// </summary>
public class UiDragDrop<TPayload>(UiMouse uiMouse, Keyboard keyboard, UiDragDropConfig config)
{
    private readonly Dictionary<EntMut, UiDragSource<TPayload>> sources = [];
    private readonly Dictionary<EntMut, TargetEntry> targets = [];
    private Action<TPayload>? onCancel;
    private UiDragStatus<TPayload> status;
    private PendingState pending;

    /// <summary>Gets the active drag-and-drop status snapshot.</summary>
    public UiDragStatus<TPayload> Status => status;
    /// <summary>Gets whether a payload is currently being dragged or held on the cursor.</summary>
    public bool IsActive => status.IsActive;
    /// <summary>Gets the active payload, or default when inactive.</summary>
    public TPayload Payload => status.Payload;
    /// <summary>Gets the currently hovered bound drop target, or default when none.</summary>
    public EntMut HoveredTarget => status.HoveredTarget;
    /// <summary>Gets whether the currently hovered drop target accepts the active payload.</summary>
    public bool CanDrop => status.CanDrop;
    /// <summary>Gets the configuration governing drag threshold and click-pickup behavior.</summary>
    public UiDragDropConfig Config => config;

    /// <summary>Creates a drag-and-drop coordinator with default press-drag-release settings.</summary>
    public UiDragDrop(UiRuntime ui) : this(ui.Mouse, ui.Keyboard, UiDragDropConfig.Default) { }

    /// <summary>Creates a drag-and-drop coordinator with explicit <paramref name="config"/>.</summary>
    public UiDragDrop(UiRuntime ui, UiDragDropConfig config) : this(ui.Mouse, ui.Keyboard, config) { }

    /// <summary>Creates a drag-and-drop coordinator with explicit drag threshold and click-pickup flag.</summary>
    public UiDragDrop(UiRuntime ui, float dragThreshold, bool allowClickPickup)
        : this(ui.Mouse, ui.Keyboard, new(dragThreshold, allowClickPickup, Vec2.Zero)) { }

    /// <summary>Mounts the update driver and click-through ghost on <paramref name="overlayLayer"/>.</summary>
    public EntMut MountOverlay(EntMut overlayLayer, Action<EntMut> configureGhost)
    {
        Node(overlayLayer)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .IsSelectableV(false)
            .IsInputDisabledV(true)
            .OnUpdateF(Update);

        Node(overlayLayer, out var ghost)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .IsSelectableV(false)
            .IsInputDisabledV(true)
            .IsDisabledF(() => !status.IsActive)
            .OffsetF(() => uiMouse.Position - overlayLayer.PositionR + config.GhostOffset);

        configureGhost(ghost);
        return ghost;
    }

    /// <summary>Registers <paramref name="node"/> as a drag/pickup source.</summary>
    public void BindSource(EntMut node, UiDragSource<TPayload> tryBegin) => sources[node] = tryBegin;
    /// <summary>Removes a previously registered drag source.</summary>
    public void UnbindSource(EntMut node) => sources.Remove(node);
    /// <summary>Registers <paramref name="node"/> as a drop target with explicit predicate and drop callback.</summary>
    public void BindTarget(EntMut node, Func<TPayload, bool> canDrop, Func<TPayload, bool> onDrop) =>
        targets[node] = new(canDrop, onDrop);
    /// <summary>Registers <paramref name="node"/> as an always-accepting drop target.</summary>
    public void BindTarget(EntMut node, Action<TPayload> onDrop) =>
        targets[node] = new(AcceptAll, payload => { onDrop(payload); return true; });
    /// <summary>Removes a previously registered drop target.</summary>
    public void UnbindTarget(EntMut node) => targets.Remove(node);
    /// <summary>Sets or clears the callback invoked when an active drag is canceled or dropped off-target.</summary>
    public void SetCancelHandler(Action<TPayload>? handler) => onCancel = handler;

    /// <summary>Programmatically places <paramref name="payload"/> into click-picked cursor state (for item swaps).</summary>
    public void BeginPickup(TPayload payload)
    {
        status = new(true, payload, default, false);
        pending.HasPending = false;
        pending.Source = default;
        pending.IsClickPicked = true;
    }

    /// <summary>Cancels any active drag and invokes the registered cancel callback.</summary>
    public void Cancel()
    {
        if (!status.IsActive)
            return;

        var payload = status.Payload;
        ClearActive();
        onCancel?.Invoke(payload);
    }

    /// <summary>Advances the drag-and-drop state machine for the current UI tick.</summary>
    public void Update()
    {
        var mainDown = uiMouse.IsMainDown;
        var mainJustPressed = mainDown && !pending.PrevMainDown;
        var mainJustReleased = !mainDown && pending.PrevMainDown;

        if (status.IsActive)
            UpdateActive(mainJustPressed, mainJustReleased);
        else UpdateIdle(mainDown, mainJustPressed, mainJustReleased);

        pending.PrevMainDown = mainDown;
    }

    private void UpdateIdle(bool mainDown, bool mainJustPressed, bool mainJustReleased)
    {
        if (pending.SuppressUntilRelease)
        {
            if (!mainDown)
                pending.SuppressUntilRelease = false;

            return;
        }

        if (mainJustPressed)
        {
            var probe = uiMouse.Pressed != default ? uiMouse.Pressed : uiMouse.Hovered;

            if (TryFindSource(probe, out var sourceNode))
            {
                pending.Source = sourceNode;
                pending.Origin = uiMouse.Position;
                pending.HasPending = true;
            }
        }
        else if (mainDown && pending.HasPending)
        {
            if ((uiMouse.Position - pending.Origin).Length >= config.DragThreshold)
            {
                var sourceNode = pending.Source;
                pending.HasPending = false;
                TryStartFromSource(sourceNode, false);
            }
        }
        else if (mainJustReleased && pending.HasPending)
        {
            var sourceNode = pending.Source;
            pending.HasPending = false;

            if (config.AllowClickPickup && NodeIsDescendantOf(uiMouse.Hovered, sourceNode))
                TryStartFromSource(sourceNode, true);
        }
    }

    private void UpdateActive(bool mainJustPressed, bool mainJustReleased)
    {
        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            Cancel();
            return;
        }

        var hasTarget = TryFindTarget(uiMouse.Hovered, out var targetNode, out var target);
        var canDrop = hasTarget && target.CanDrop(status.Payload);
        status = status with { HoveredTarget = targetNode, CanDrop = canDrop };

        if (!pending.IsClickPicked)
        {
            if (mainJustReleased)
                CompleteDrop(hasTarget, canDrop, target);

            return;
        }

        if (mainJustPressed)
        {
            pending.SuppressUntilRelease = true;
            CompleteDrop(hasTarget, canDrop, target);
        }
    }

    private void CompleteDrop(bool hasTarget, bool canDrop, TargetEntry target)
    {
        var payload = status.Payload;
        ClearActive();

        if (hasTarget && canDrop && target.OnDrop(payload))
            return;

        onCancel?.Invoke(payload);
    }

    private void TryStartFromSource(EntMut sourceNode, bool clickPicked)
    {
        if (!sourceNode.IsAlive || !sources.TryGetValue(sourceNode, out var tryBegin) || !tryBegin(out var payload))
            return;

        status = new(true, payload, default, false);
        pending.IsClickPicked = clickPicked;
    }

    private bool TryFindSource(EntMut start, out EntMut found)
    {
        for (var current = start; current != default && current.IsAlive; current = current.UiParent)
        {
            if (sources.ContainsKey(current))
            {
                found = current;
                return true;
            }
        }

        found = default;
        return false;
    }

    private bool TryFindTarget(EntMut start, out EntMut foundNode, out TargetEntry entry)
    {
        for (var current = start; current != default && current.IsAlive; current = current.UiParent)
        {
            if (targets.TryGetValue(current, out entry))
            {
                foundNode = current;
                return true;
            }
        }

        foundNode = default;
        entry = default;
        return false;
    }

    private void ClearActive()
    {
        status = default;
        pending.IsClickPicked = false;
    }

    private static bool AcceptAll(TPayload payload) => true;

    private readonly record struct TargetEntry(Func<TPayload, bool> CanDrop, Func<TPayload, bool> OnDrop);

    private struct PendingState
    {
        public EntMut Source;
        public Vec2 Origin;
        public bool HasPending;
        public bool IsClickPicked;
        public bool PrevMainDown;
        public bool SuppressUntilRelease;
    }
}
