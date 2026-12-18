namespace AlvorKit;

/// <summary>Metadata, default bindings, active bindings, and options for one registered input action.</summary>
public class InputActionDefinition
{
    private readonly InputActionId id;
    private readonly InputActionKind kind;
    private readonly string displayName;
    private readonly string category;
    private readonly int playerIndex;
    private readonly InputActionOptions defaultOptions;
    private readonly InputBinding[] defaultBindings;
    private DefinitionState state;

    /// <summary>Gets the unique context and action name.</summary>
    public InputActionId Id => id;

    /// <summary>Gets the action value kind.</summary>
    public InputActionKind Kind => kind;

    /// <summary>Gets the human-readable action label shown in menus and tooltips.</summary>
    public string DisplayName => displayName;

    /// <summary>Gets the UI category grouping for this action.</summary>
    public string Category => category;

    /// <summary>Gets the zero-based player owner, or <see cref="InputPlayerRouting.AnyPlayer"/> for shared actions.</summary>
    public int PlayerIndex => playerIndex;

    /// <summary>Gets the optional plain-English direction label for a 1D axis Negative end.</summary>
    public string? NegativeLabel => state.NegativeLabel;

    /// <summary>Gets the optional plain-English direction label for a 1D axis Positive end.</summary>
    public string? PositiveLabel => state.PositiveLabel;

    /// <summary>Gets the factory default action options.</summary>
    public InputActionOptions DefaultOptions => defaultOptions;

    /// <summary>Gets the factory default bindings.</summary>
    public ReadOnlySpan<InputBinding> DefaultBindings => defaultBindings;

    /// <summary>Gets the currently active bindings.</summary>
    public ReadOnlySpan<InputBinding> Bindings => state.Bindings;

    /// <summary>Gets whether the user explicitly overrode this action (including clearing it to empty).</summary>
    public bool IsOverridden => state.IsOverridden;

    /// <summary>Gets the current effective action options.</summary>
    public InputActionOptions Options => state.Options;

    /// <summary>Creates a registered action definition with default bindings and options.</summary>
    internal InputActionDefinition(
        InputActionId id,
        InputActionKind kind,
        string displayName,
        string category,
        int playerIndex,
        InputActionOptions defaultOptions,
        ReadOnlySpan<InputBinding> defaultBindings)
    {
        this.id = id;
        this.kind = kind;
        this.displayName = displayName;
        this.category = category;
        this.playerIndex = playerIndex;
        this.defaultOptions = defaultOptions;
        this.defaultBindings = [.. defaultBindings];
        state = new()
        {
            Bindings = [.. defaultBindings],
            Options = defaultOptions
        };
    }

    internal void SetBindings(ReadOnlySpan<InputBinding> bindings, bool isOverridden)
    {
        state.Bindings = [.. bindings];
        state.IsOverridden = isOverridden;
    }

    internal void SetOptions(InputActionOptions options) => state.Options = options;

    internal void SetAxisLabels(string negativeLabel, string positiveLabel)
    {
        state.NegativeLabel = negativeLabel;
        state.PositiveLabel = positiveLabel;
    }

    internal void ResetToDefaults()
    {
        state.Bindings = [.. defaultBindings];
        state.Options = defaultOptions;
        state.IsOverridden = false;
    }

    private struct DefinitionState
    {
        public InputBinding[] Bindings;
        public InputActionOptions Options;
        public bool IsOverridden;
        public string? NegativeLabel;
        public string? PositiveLabel;
    }
}
