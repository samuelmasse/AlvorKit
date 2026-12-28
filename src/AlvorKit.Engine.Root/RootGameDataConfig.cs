namespace AlvorKit;

/// <summary>Root-scope retail game-data directory override shared across reverse-engineered games.</summary>
[Root]
public record RootGameDataConfig
{
    /// <summary>Gets an explicit override directory containing retail game assets.</summary>
    [ConfigOption("Explicit path to the retail game data directory.")]
    public string? GameData { get; init; }
}
