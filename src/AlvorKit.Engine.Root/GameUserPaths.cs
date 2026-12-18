namespace AlvorKit;

/// <summary>Resolves the standard user-owned settings, controls, and saves directory under <c>Documents/My Games/&lt;Game&gt;</c>.</summary>
public class GameUserPaths
{
    private readonly string rootDirectory;

    /// <summary>Gets the root user-data directory for the game.</summary>
    public string RootDirectory => rootDirectory;

    /// <summary>Gets the path to the persisted window configuration file (<c>window.toml</c>).</summary>
    public string WindowConfigPath => Path.Combine(rootDirectory, "window.toml");

    /// <summary>Gets the path to the persisted control bindings file (<c>controls.toml</c>).</summary>
    public string ControlsConfigPath => Path.Combine(rootDirectory, "controls.toml");

    /// <summary>Gets the path to the game settings file (<c>settings.toml</c>).</summary>
    public string SettingsPath => Path.Combine(rootDirectory, "settings.toml");

    /// <summary>Gets the default savegames directory (<c>Saves</c>).</summary>
    public string SavesDirectory => Path.Combine(rootDirectory, "Saves");

    /// <summary>Creates standard user paths rooted under <c>Documents/My Games/&lt;gameName&gt;</c>.</summary>
    public GameUserPaths(string gameName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameName);
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var baseDir = string.IsNullOrWhiteSpace(documents)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : documents;
        rootDirectory = Path.Combine(baseDir, "My Games", gameName);
    }

    private GameUserPaths(string explicitRoot, bool isExplicit) =>
        rootDirectory = isExplicit ? Path.GetFullPath(explicitRoot) : explicitRoot;

    /// <summary>Creates user paths rooted at an explicit directory (for CLI overrides or isolated tests).</summary>
    public static GameUserPaths FromRoot(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        return new(rootDirectory, true);
    }

    /// <summary>Resolves a relative path beneath <see cref="RootDirectory"/>.</summary>
    public string Resolve(string relativePath) => Path.Combine(rootDirectory, relativePath);

    /// <summary>Creates <see cref="RootDirectory"/> if it does not yet exist.</summary>
    public void EnsureCreated() => Directory.CreateDirectory(rootDirectory);
}
