namespace AlvorKit;

/// <summary>Declarative startup specification shared by a game's Release and <c>.Dev</c> launchers.</summary>
public record GameLaunchSpec
{
    /// <summary>Gets the canonical game name used for <c>Documents/My Games/&lt;Game&gt;</c>.</summary>
    public required string GameName { get; init; }

    /// <summary>Gets the environment variable prefix (for example <c>"SOULSRE"</c>).</summary>
    public required string EnvPrefix { get; init; }

    /// <summary>Gets the plain-English description displayed in CLI <c>--help</c>.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the factory that creates the graphics host when launching a window.</summary>
    public required Func<IGraphicsHost> CreateGraphicsHost { get; init; }

    /// <summary>Gets the optional callback that registers game-specific configuration records on the builder.</summary>
    public Action<ConfigBuilder>? ConfigureConfig { get; init; }

    /// <summary>Gets the factory that creates shared root setups applied to both Release and <c>.Dev</c> launches.</summary>
    public required Func<ConfigLoadResult, GameUserPaths, IRootSetup[]> CreateSharedSetups { get; init; }

    /// <summary>Gets the optional callback that registers additional root-scope services before state loading.</summary>
    public Action<RootScope>? ConfigureRoot { get; init; }
}
