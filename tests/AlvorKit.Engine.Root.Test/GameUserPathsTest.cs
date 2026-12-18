namespace AlvorKit;

/// <summary>Tests <see cref="GameUserPaths"/> directory resolution and <see cref="AtomicFile"/> atomic writes.</summary>
[TestClass]
public class GameUserPathsTest
{
    /// <summary>Resolves standard user config, save, mod, log, game-data, and local cache paths.</summary>
    [TestMethod]
    public void FromRootResolvesStandardUserAndCacheDirectories()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Engine.Root");
        var userRoot = Path.Combine(workspace.Root, "User");
        var cacheRoot = Path.Combine(workspace.Root, "Cache");

        var paths = GameUserPaths.FromRoot(userRoot, cacheRoot);

        Assert.AreEqual(Path.GetFullPath(userRoot), paths.RootDirectory);
        Assert.AreEqual(Path.GetFullPath(cacheRoot), paths.LocalCacheDirectory);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "Window.toml"), paths.WindowConfigPath);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "Controls.toml"), paths.ControlsConfigPath);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "Settings.toml"), paths.SettingsPath);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "Saves"), paths.SavesDirectory);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "Mods"), paths.ModsDirectory);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "Logs"), paths.LogsDirectory);
        Assert.AreEqual(Path.Combine(paths.RootDirectory, "GameData"), paths.GameDataDirectory);
        Assert.AreEqual(Path.Combine(paths.LocalCacheDirectory, "Shaders"), paths.ResolveCache("Shaders"));
    }

    /// <summary>Writes and replaces files atomically without leaving temporary files behind.</summary>
    [TestMethod]
    public void AtomicFileReplacesContentsWithoutLeavingTempFiles()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Engine.Root");
        var target = Path.Combine(workspace.Root, "nested", "Settings.toml");

        AtomicFile.WriteAllText(target, "first");
        AtomicFile.WriteAllText(target, "second");

        Assert.AreEqual("second", File.ReadAllText(target));
        Assert.HasCount(1, Directory.GetFiles(Path.Combine(workspace.Root, "nested")));
    }
}
