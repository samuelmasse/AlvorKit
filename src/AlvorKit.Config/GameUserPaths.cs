namespace AlvorKit;

/// <summary>Resolves the standard user-owned settings, controls, saves, mods, logs, and local cache paths for a game.</summary>
public class GameUserPaths
{
    private const string LaunchDirEnvVar = "ALVOR_LAUNCH_DIR";

    private static readonly Regex SnapshotFolderRegex = new(@"^(?<config>.+)~[0-9a-f]{16}$", RegexOptions.Compiled);

    private readonly string rootDirectory;
    private readonly string localCacheDirectory;

    /// <summary>Gets the root user-data directory for the game (<c>Documents/My Games/&lt;Game&gt;</c>).</summary>
    public string RootDirectory => rootDirectory;

    /// <summary>Gets the machine-local cache directory for regenerable caches (<c>%LOCALAPPDATA%/&lt;Game&gt;/Cache</c> on Windows).</summary>
    public string LocalCacheDirectory => localCacheDirectory;

    /// <summary>Gets the path to the read-only startup override file (<c>Config.toml</c>).</summary>
    public string ConfigPath => Path.Combine(rootDirectory, "Config.toml");

    /// <summary>Gets the path to the persisted window configuration file (<c>Window.toml</c>).</summary>
    public string WindowConfigPath => Path.Combine(rootDirectory, "Window.toml");

    /// <summary>Gets the path to the persisted control bindings file (<c>Controls.toml</c>).</summary>
    public string ControlsConfigPath => Path.Combine(rootDirectory, "Controls.toml");

    /// <summary>Gets the path to the game settings file (<c>Settings.toml</c>).</summary>
    public string SettingsPath => Path.Combine(rootDirectory, "Settings.toml");

    /// <summary>Gets the default savegames directory (<c>Saves</c>).</summary>
    public string SavesDirectory => Path.Combine(rootDirectory, "Saves");

    /// <summary>Gets the user mods directory (<c>Mods</c>).</summary>
    public string ModsDirectory => Path.Combine(rootDirectory, "Mods");

    /// <summary>Gets the user logs directory (<c>Logs</c>).</summary>
    public string LogsDirectory => Path.Combine(rootDirectory, "Logs");

    /// <summary>Gets the optional retail game-data drop-in directory (<c>GameData</c>).</summary>
    public string GameDataDirectory => Path.Combine(rootDirectory, "GameData");

    /// <summary>Creates standard user paths rooted under <c>Documents/My Games/&lt;gameName&gt;</c>.</summary>
    public GameUserPaths(string gameName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameName);
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var baseDir = string.IsNullOrWhiteSpace(documents)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : documents;
        rootDirectory = Path.Combine(baseDir, "My Games", gameName);
        localCacheDirectory = ResolveDefaultCacheDirectory(gameName, rootDirectory);
    }

    private GameUserPaths(string explicitRoot, string explicitCache)
    {
        rootDirectory = Path.GetFullPath(explicitRoot);
        localCacheDirectory = Path.GetFullPath(explicitCache);
    }

    /// <summary>Creates user paths rooted at an explicit directory (for CLI overrides or isolated tests).</summary>
    public static GameUserPaths FromRoot(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        var fullRoot = Path.GetFullPath(rootDirectory);
        return new(fullRoot, Path.Combine(fullRoot, "Cache"));
    }

    /// <summary>Creates user paths with explicit user-data and local-cache root directories.</summary>
    public static GameUserPaths FromRoot(string rootDirectory, string localCacheDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(localCacheDirectory);
        return new(rootDirectory, localCacheDirectory);
    }

    /// <summary>Resolves the canonical executable launch directory, mapping run-snapshot folders back to the output folder.</summary>
    public static string GetLaunchDirectory()
    {
        var explicitDir = Environment.GetEnvironmentVariable(LaunchDirEnvVar);

        if (!string.IsNullOrWhiteSpace(explicitDir))
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(explicitDir));

        return ResolveCanonicalLaunchDirectory(AppContext.BaseDirectory);
    }

    /// <summary>Maps an immutable snapshot directory such as <c>Release~&lt;hash&gt;</c> back to its sibling <c>Release</c> directory.</summary>
    public static string ResolveCanonicalLaunchDirectory(string baseDirectory)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory));
        var leaf = Path.GetFileName(full);
        var match = SnapshotFolderRegex.Match(leaf);

        if (match.Success)
        {
            var parent = Path.GetDirectoryName(full);

            if (!string.IsNullOrEmpty(parent))
            {
                var canonical = Path.Combine(parent, match.Groups["config"].Value);

                if (Directory.Exists(canonical))
                    return canonical;
            }
        }

        return full;
    }

    /// <summary>Resolves a relative path beneath <see cref="RootDirectory"/>.</summary>
    public string Resolve(string relativePath) => Path.Combine(rootDirectory, relativePath);

    /// <summary>Resolves a relative path beneath <see cref="LocalCacheDirectory"/>.</summary>
    public string ResolveCache(string relativePath) => Path.Combine(localCacheDirectory, relativePath);

    /// <summary>Creates <see cref="RootDirectory"/> if it does not yet exist.</summary>
    public void EnsureCreated() => Directory.CreateDirectory(rootDirectory);

    /// <summary>Creates <see cref="LocalCacheDirectory"/> if it does not yet exist.</summary>
    public void EnsureCacheCreated() => Directory.CreateDirectory(localCacheDirectory);

    private static string ResolveDefaultCacheDirectory(string gameName, string fallbackRoot)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (!string.IsNullOrWhiteSpace(localAppData))
            return Path.Combine(localAppData, gameName, "Cache");

        return Path.Combine(fallbackRoot, "Cache");
    }
}
