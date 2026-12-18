namespace AlvorKit;

/// <summary>Pure in-memory document representation of a persisted <c>controls.toml</c> configuration.</summary>
public class InputBindingsDocument(
    int schemaVersion,
    string preset,
    InputSettings settings,
    IReadOnlyDictionary<InputActionId, InputActionOverride> actions)
{
    /// <summary>Current controls configuration schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    private readonly string resolvedPreset = string.IsNullOrWhiteSpace(preset) ? "default" : preset;
    private readonly Dictionary<InputActionId, InputActionOverride> copiedActions = CopyActions(actions);

    /// <summary>Gets the schema version of this document.</summary>
    public int SchemaVersion => schemaVersion;

    /// <summary>Gets the active preset name (for example <c>default</c>).</summary>
    public string Preset => resolvedPreset;

    /// <summary>Gets the global input tuning settings.</summary>
    public InputSettings Settings => settings;

    /// <summary>Gets per-action binding and option entries keyed by <see cref="InputActionId"/>.</summary>
    public IReadOnlyDictionary<InputActionId, InputActionOverride> Actions => copiedActions;

    private static Dictionary<InputActionId, InputActionOverride> CopyActions(
        IReadOnlyDictionary<InputActionId, InputActionOverride> source)
    {
        var result = new Dictionary<InputActionId, InputActionOverride>(source.Count);

        foreach (var pair in source)
            result.Add(pair.Key, pair.Value);

        return result;
    }
}
