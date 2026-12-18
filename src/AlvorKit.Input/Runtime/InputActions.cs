namespace AlvorKit;

/// <summary>Central runtime coordinator owning input contexts, actions, presets, player routing, and per-frame evaluation.</summary>
public class InputActions
{
    /// <summary>Reserved context name for active text editing (blocks keyboard shortcuts and engine hotkeys).</summary>
    public const string TextEntryContextName = "TextEntry";

    /// <summary>Reserved context name for interactive press-to-bind capture (blocks all lower contexts).</summary>
    public const string RebindCaptureContextName = "RebindCapture";

    private readonly Keyboard keyboard;
    private readonly Mouse mouse;
    private readonly Gamepads gamepads;
    private readonly InputDeviceTracker devices;
    private readonly InputEvaluator evaluator;
    private readonly List<InputContext> sortedContexts = [];
    private readonly List<InputActionDefinition> definitions = [];
    private RegistryState state;

    /// <summary>Raised whenever bindings, presets, or settings change.</summary>
    public event Action? Changed;

    /// <summary>Gets the active device and controller glyph tracker.</summary>
    public InputDeviceTracker Devices => devices;

    /// <summary>Gets the reserved TextEntry blocking context (acquire a lease while editing text).</summary>
    public InputContext TextEntryContext => state.TextEntry;

    /// <summary>Gets the reserved RebindCapture blocking context (acquired while capturing a new binding).</summary>
    public InputContext RebindCaptureContext => state.RebindCapture;

    /// <summary>Gets all registered contexts ordered from highest to lowest evaluation priority.</summary>
    public IReadOnlyList<InputContext> Contexts => sortedContexts;

    /// <summary>Gets all registered action definitions in registration order.</summary>
    public IReadOnlyList<InputActionDefinition> Definitions => definitions;

    /// <summary>Gets all registered named presets.</summary>
    public IReadOnlyDictionary<string, InputPreset> Presets => state.Presets;

    /// <summary>Gets the active preset name (defaults to <c>Default</c>).</summary>
    public string ActivePreset => state.ActivePreset;

    /// <summary>Gets a monotonically increasing revision incremented whenever bindings, presets, or settings change.</summary>
    public long Revision => state.Revision;

    /// <summary>Gets the number of configured local players (1 for single-player games).</summary>
    public int PlayerCount => state.Players.Length;

    /// <summary>Gets the active player routing assignments indexed by zero-based player slot.</summary>
    public ReadOnlySpan<InputPlayerRouting> PlayerRoutings => state.Players;

    /// <summary>Gets or sets the global user input tuning settings.</summary>
    public InputSettings Settings
    {
        get => state.Settings;
        set { state.Settings = value; NotifyChanged(); }
    }

    /// <summary>Gets any pending multi-step sequence prefix steps waiting for a follow-up key.</summary>
    public ReadOnlySpan<InputStep> PendingSequenceSteps => evaluator.PendingSequenceSteps;

    /// <summary>Gets the underlying keyboard reader.</summary>
    internal Keyboard Keyboard => keyboard;

    /// <summary>Gets the underlying mouse reader.</summary>
    internal Mouse Mouse => mouse;

    /// <summary>Gets the underlying gamepads reader.</summary>
    internal Gamepads Gamepads => gamepads;

    /// <summary>Creates an input action coordinator attached to a <see cref="WindowLoop"/>.</summary>
    public InputActions(WindowLoop window)
    {
        keyboard = new(window);
        mouse = new(window);
        gamepads = new(window);
        devices = new(keyboard, mouse, gamepads);
        evaluator = new(keyboard, mouse, gamepads, devices);
        state = new()
        {
            ContextsByName = [],
            ActionsById = [],
            Presets = [],
            PendingOverrides = [],
            ActionContexts = new InputContext[16],
            Players = [InputPlayerRouting.AnyDevice],
            DefaultPlayers = [InputPlayerRouting.AnyDevice],
            PendingPlayerOverrides = [],
            Digitals = new DigitalActionState[16],
            Axes = new AxisActionState[16],
            Vectors = new Vector2ActionState[16],
            ActivePreset = "Default",
            Settings = InputSettings.Default
        };

        state.TextEntry = DefineContext(TextEntryContextName, InputPriority.TextEntry, InputBlockPolicy.BlockKeyboard, false);
        state.RebindCapture = DefineContext(RebindCaptureContextName, InputPriority.RebindCapture, InputBlockPolicy.BlockAll, false);
    }

    /// <summary>Defines or returns an existing prioritized input context.</summary>
    public InputContext DefineContext(string name, int priority, InputBlockPolicy blockPolicy, bool initiallyEnabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (state.ContextsByName.TryGetValue(name, out var existing))
            return existing;

        var context = new InputContext(name, priority, blockPolicy, initiallyEnabled);
        state.ContextsByName.Add(name, context);
        sortedContexts.Add(context);
        sortedContexts.Sort(static (a, b) => b.Priority.CompareTo(a.Priority));
        return context;
    }

    /// <summary>Defines or returns an existing enabled pass-through context at <paramref name="priority"/>.</summary>
    public InputContext DefineContext(string name, int priority) =>
        DefineContext(name, priority, InputBlockPolicy.PassThrough, true);

    /// <summary>Looks up a registered context by name.</summary>
    public bool TryGetContext(string name, [NotNullWhen(true)] out InputContext? context) =>
        state.ContextsByName.TryGetValue(name, out context);

    /// <summary>Configures default routing for a zero-based local player slot, honoring loaded config overrides.</summary>
    public void SetPlayerRouting(int playerIndex, InputPlayerRouting routing)
    {
        EnsurePlayerCapacity(playerIndex);
        state.DefaultPlayers[playerIndex] = routing;
        state.Players[playerIndex] = playerIndex < state.PendingPlayerOverrides.Length
            ? state.PendingPlayerOverrides[playerIndex]
            : routing;
    }

    /// <summary>Overrides runtime routing for a zero-based local player slot and notifies persistence listeners.</summary>
    public void OverridePlayerRouting(int playerIndex, InputPlayerRouting routing)
    {
        EnsurePlayerCapacity(playerIndex);
        state.Players[playerIndex] = routing;

        if (playerIndex >= state.PendingPlayerOverrides.Length)
        {
            var oldLength = state.PendingPlayerOverrides.Length;
            Array.Resize(ref state.PendingPlayerOverrides, playerIndex + 1);

            for (var i = oldLength; i < state.PendingPlayerOverrides.Length; i++)
                state.PendingPlayerOverrides[i] = state.Players[i];
        }

        state.PendingPlayerOverrides[playerIndex] = routing;
        NotifyChanged();
    }

    /// <summary>Defines or returns a digital action with default discrete-shortcut options.</summary>
    public DigitalAction DefineDigital(string context, string name, string displayName, params ReadOnlySpan<InputBinding> defaults) =>
        DefineDigital(context, name, displayName, context, InputPlayerRouting.AnyPlayer, InputActionOptions.DefaultDigital, defaults);

    /// <summary>Defines or returns a digital action with explicit options and player index.</summary>
    public DigitalAction DefineDigital(
        string context,
        string name,
        string displayName,
        string category,
        int playerIndex,
        InputActionOptions options,
        params ReadOnlySpan<InputBinding> defaults)
    {
        var idx = RegisterAction(context, name, InputActionKind.Digital, displayName, category, playerIndex, options, defaults);
        return new(this, idx);
    }

    /// <summary>Defines or returns a 1D axis action with default axis options.</summary>
    public AxisAction DefineAxis(string context, string name, string displayName, params ReadOnlySpan<InputBinding> defaults) =>
        DefineAxis(context, name, displayName, context, InputPlayerRouting.AnyPlayer, InputActionOptions.DefaultAxis, defaults);

    /// <summary>Defines or returns a 1D axis action with explicit options and player index.</summary>
    public AxisAction DefineAxis(
        string context,
        string name,
        string displayName,
        string category,
        int playerIndex,
        InputActionOptions options,
        params ReadOnlySpan<InputBinding> defaults)
    {
        var idx = RegisterAction(context, name, InputActionKind.Axis, displayName, category, playerIndex, options, defaults);
        return new(this, idx);
    }

    /// <summary>Defines or returns a 2D normalized movement vector action.</summary>
    public Vector2Action DefineVector2(string context, string name, string displayName, params ReadOnlySpan<InputBinding> defaults) =>
        DefineVector2(context, name, displayName, context, InputPlayerRouting.AnyPlayer, InputActionOptions.DefaultMove, defaults);

    /// <summary>Defines or returns a 2D vector action with explicit options and player index.</summary>
    public Vector2Action DefineVector2(
        string context,
        string name,
        string displayName,
        string category,
        int playerIndex,
        InputActionOptions options,
        params ReadOnlySpan<InputBinding> defaults)
    {
        var idx = RegisterAction(context, name, InputActionKind.Vector2, displayName, category, playerIndex, options, defaults);
        return new(this, idx);
    }

    /// <summary>Registers a named control preset (for example <c>classic</c> or <c>modern</c>).</summary>
    public void RegisterPreset(InputPreset preset) => state.Presets[preset.Name] = preset;

    /// <summary>Looks up a registered action definition by identifier.</summary>
    public bool TryGetDefinition(InputActionId id, [NotNullWhen(true)] out InputActionDefinition? definition)
    {
        if (state.ActionsById.TryGetValue(id, out var idx))
        {
            definition = definitions[idx];
            return true;
        }

        definition = null;
        return false;
    }

    /// <summary>Looks up a registered action definition by <c>Context.Name</c>.</summary>
    public bool TryGetDefinition(string fullName, [NotNullWhen(true)] out InputActionDefinition? definition)
    {
        if (InputActionId.TryParse(fullName, out var id))
            return TryGetDefinition(id, out definition);

        definition = null;
        return false;
    }

    /// <summary>Replaces all bindings for <paramref name="id"/> (passing an empty span explicitly unbinds it).</summary>
    public void SetBindings(InputActionId id, params ReadOnlySpan<InputBinding> bindings)
    {
        var def = definitions[state.ActionsById[id]];
        def.SetBindings(bindings, true);
        NotifyChanged();
    }

    /// <summary>Updates per-action options for <paramref name="id"/>.</summary>
    public void SetActionOptions(InputActionId id, InputActionOptions options)
    {
        var def = definitions[state.ActionsById[id]];
        def.SetOptions(options);
        NotifyChanged();
    }

    /// <summary>Resets one action to the active preset (or factory defaults).</summary>
    public void ResetAction(InputActionId id)
    {
        InputActionDocumentMapper.ApplyPresetOrDefault(definitions[state.ActionsById[id]], state.ActivePreset, state.Presets);
        NotifyChanged();
    }

    /// <summary>Applies a named preset (or <c>Default</c>) across all registered actions and clears user overrides.</summary>
    public void ApplyPreset(string presetName)
    {
        state.ActivePreset = string.IsNullOrWhiteSpace(presetName) ? "Default" : presetName;
        state.PendingOverrides.Clear();

        for (var i = 0; i < definitions.Count; i++)
            InputActionDocumentMapper.ApplyPresetOrDefault(definitions[i], state.ActivePreset, state.Presets);

        NotifyChanged();
    }

    /// <summary>Resets all actions, player routing overrides, and global settings back to factory defaults.</summary>
    public void ResetAll()
    {
        state.Settings = InputSettings.Default;
        state.PendingPlayerOverrides = [];

        for (var i = 0; i < state.Players.Length; i++)
            state.Players[i] = state.DefaultPlayers[i];

        ApplyPreset("Default");
    }

    /// <summary>Evaluates active device tracking and all prioritized input contexts for one frame.</summary>
    public void Update(double delta)
    {
        devices.Update();
        evaluator.Evaluate(
            delta,
            sortedContexts,
            definitions,
            state.ActionContexts,
            state.Settings,
            state.Players,
            state.Digitals,
            state.Axes,
            state.Vectors);
    }

    /// <summary>Applies a loaded controls document, preserving overrides for actions and players registered later.</summary>
    public void ApplyDocument(InputBindingsDocument document)
    {
        state.Settings = document.Settings;
        state.PendingOverrides.Clear();
        state.PendingPlayerOverrides = [.. document.Players];

        for (var i = 0; i < state.PendingPlayerOverrides.Length && i < state.Players.Length; i++)
            state.Players[i] = state.PendingPlayerOverrides[i];

        foreach (var pair in document.Actions)
            state.PendingOverrides[pair.Key] = pair.Value;

        for (var i = 0; i < definitions.Count; i++)
            InputActionDocumentMapper.ApplyLoadedOrDefault(definitions[i], state.ActivePreset, state.Presets, state.PendingOverrides);

        NotifyChanged();
    }

    /// <summary>Exports registered actions, metadata, multiplayer routing, pending mod overrides, and global settings.</summary>
    public InputBindingsDocument ExportDocument() =>
        InputActionDocumentMapper.Export(state.Settings, definitions, state.PendingOverrides, state.Players);

    internal InputActionDefinition GetDefinition(int index) => definitions[index];
    internal ref readonly DigitalActionState ReadDigital(int index) => ref state.Digitals[index];
    internal ref readonly AxisActionState ReadAxis(int index) => ref state.Axes[index];
    internal ref readonly Vector2ActionState ReadVector2(int index) => ref state.Vectors[index];

    internal void ConsumeAction(int index)
    {
        if (definitions[index].Kind == InputActionKind.Digital)
            state.Digitals[index].ClearEdges();
        else if (definitions[index].Kind == InputActionKind.Axis)
            state.Axes[index].ClearOutput();
        else state.Vectors[index].ClearOutput();
    }

    internal void SuppressUntilRelease(int index)
    {
        state.Digitals[index].SuppressedUntilRelease = true;
        state.Digitals[index].ClearEdges();
    }

    internal void ResetToggle(int index) => state.Digitals[index].ToggleActive = false;

    private int RegisterAction(
        string contextName,
        string name,
        InputActionKind kind,
        string displayName,
        string category,
        int playerIndex,
        InputActionOptions options,
        ReadOnlySpan<InputBinding> defaults)
    {
        var id = new InputActionId(contextName, name);

        if (state.ActionsById.TryGetValue(id, out var existing))
            return existing;

        var ctx = DefineContext(contextName, InputPriority.Gameplay);
        var idx = definitions.Count;
        EnsureCapacity(idx + 1);
        var definition = new InputActionDefinition(id, kind, displayName, category, playerIndex, options, defaults);
        definitions.Add(definition);
        state.ActionsById.Add(id, idx);
        state.ActionContexts[idx] = ctx;
        InputActionDocumentMapper.ApplyLoadedOrDefault(definition, state.ActivePreset, state.Presets, state.PendingOverrides);
        state.Revision++;
        return idx;
    }

    private void NotifyChanged()
    {
        state.Revision++;
        Changed?.Invoke();
    }

    private void EnsurePlayerCapacity(int playerIndex)
    {
        if (playerIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(playerIndex));

        if (playerIndex < state.Players.Length)
            return;

        var oldLength = state.Players.Length;
        Array.Resize(ref state.Players, playerIndex + 1);
        Array.Resize(ref state.DefaultPlayers, playerIndex + 1);

        for (var i = oldLength; i < state.Players.Length; i++)
        {
            state.DefaultPlayers[i] = InputPlayerRouting.AnyDevice;
            state.Players[i] = i < state.PendingPlayerOverrides.Length
                ? state.PendingPlayerOverrides[i]
                : InputPlayerRouting.AnyDevice;
        }
    }

    private void EnsureCapacity(int required)
    {
        if (required <= state.ActionContexts.Length)
            return;

        var next = Math.Max(required, state.ActionContexts.Length * 2);
        Array.Resize(ref state.ActionContexts, next);
        Array.Resize(ref state.Digitals, next);
        Array.Resize(ref state.Axes, next);
        Array.Resize(ref state.Vectors, next);
    }

    private struct RegistryState
    {
        public Dictionary<string, InputContext> ContextsByName;
        public Dictionary<InputActionId, int> ActionsById;
        public Dictionary<string, InputPreset> Presets;
        public Dictionary<InputActionId, InputActionOverride> PendingOverrides;
        public InputContext[] ActionContexts;
        public InputPlayerRouting[] Players;
        public InputPlayerRouting[] DefaultPlayers;
        public InputPlayerRouting[] PendingPlayerOverrides;
        public DigitalActionState[] Digitals;
        public AxisActionState[] Axes;
        public Vector2ActionState[] Vectors;
        public InputContext TextEntry;
        public InputContext RebindCapture;
        public string ActivePreset;
        public InputSettings Settings;
        public long Revision;
    }
}
