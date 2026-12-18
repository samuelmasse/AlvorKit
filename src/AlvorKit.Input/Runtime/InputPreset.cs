namespace AlvorKit;

/// <summary>Named control preset supplying replacement default bindings for a set of actions.</summary>
public class InputPreset
{
    private readonly string name;
    private readonly string displayName;
    private readonly Dictionary<InputActionId, InputBinding[]> bindings;

    /// <summary>Gets the canonical preset identifier stored in <c>controls.toml</c>.</summary>
    public string Name => name;

    /// <summary>Gets the human-readable preset name shown in settings menus.</summary>
    public string DisplayName => displayName;

    /// <summary>Gets all action binding overrides defined by this preset.</summary>
    public IReadOnlyDictionary<InputActionId, InputBinding[]> Bindings => bindings;

    /// <summary>Creates a named input preset.</summary>
    public InputPreset(string name, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        this.name = name;
        this.displayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        bindings = [];
    }

    /// <summary>Assigns bindings for <paramref name="action"/> in this preset and returns this preset for chaining.</summary>
    public InputPreset Set(InputActionId action, params ReadOnlySpan<InputBinding> actionBindings)
    {
        bindings[action] = [.. actionBindings];
        return this;
    }

    /// <summary>Assigns bindings for <paramref name="context"/> and <paramref name="name"/> and returns this preset.</summary>
    public InputPreset Set(string context, string name, params ReadOnlySpan<InputBinding> actionBindings) =>
        Set(new(context, name), actionBindings);
}
