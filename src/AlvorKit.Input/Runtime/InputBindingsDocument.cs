namespace AlvorKit;

/// <summary>Pure in-memory document representation of a persisted <c>Controls.toml</c> configuration.</summary>
public class InputBindingsDocument(
    InputSettings settings,
    IReadOnlyDictionary<InputActionId, InputActionOverride> actions,
    IReadOnlyList<InputPlayerRouting> players,
    IReadOnlyDictionary<InputActionId, InputActionMetadata> metadata)
{
    private static readonly Dictionary<InputActionId, InputActionMetadata> EmptyMetadata = [];

    private readonly Dictionary<InputActionId, InputActionOverride> copiedActions = CopyActions(actions);
    private readonly InputPlayerRouting[] copiedPlayers = [.. players];
    private readonly Dictionary<InputActionId, InputActionMetadata> copiedMetadata = CopyMetadata(metadata);

    /// <summary>Gets the global input tuning settings.</summary>
    public InputSettings Settings => settings;

    /// <summary>Gets per-action binding and option entries keyed by <see cref="InputActionId"/>.</summary>
    public IReadOnlyDictionary<InputActionId, InputActionOverride> Actions => copiedActions;

    /// <summary>Gets player device routing entries for local multiplayer games (empty for single-player games).</summary>
    public IReadOnlyList<InputPlayerRouting> Players => copiedPlayers;

    /// <summary>Gets optional descriptive metadata for registered actions used when writing comments.</summary>
    public IReadOnlyDictionary<InputActionId, InputActionMetadata> Metadata => copiedMetadata;

    /// <summary>Creates a single-player document with no player routing table or descriptive metadata.</summary>
    public InputBindingsDocument(InputSettings settings, IReadOnlyDictionary<InputActionId, InputActionOverride> actions)
        : this(settings, actions, [], EmptyMetadata) { }

    /// <summary>Creates a document with optional player routing entries and no descriptive metadata.</summary>
    public InputBindingsDocument(
        InputSettings settings,
        IReadOnlyDictionary<InputActionId, InputActionOverride> actions,
        IReadOnlyList<InputPlayerRouting> players)
        : this(settings, actions, players, EmptyMetadata) { }

    private static Dictionary<InputActionId, InputActionOverride> CopyActions(
        IReadOnlyDictionary<InputActionId, InputActionOverride> source)
    {
        var result = new Dictionary<InputActionId, InputActionOverride>(source.Count);

        foreach (var pair in source)
            result.Add(pair.Key, pair.Value);

        return result;
    }

    private static Dictionary<InputActionId, InputActionMetadata> CopyMetadata(
        IReadOnlyDictionary<InputActionId, InputActionMetadata> source)
    {
        if (source.Count == 0)
            return EmptyMetadata;

        var result = new Dictionary<InputActionId, InputActionMetadata>(source.Count);

        foreach (var pair in source)
            result.Add(pair.Key, pair.Value);

        return result;
    }
}
