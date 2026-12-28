namespace AlvorKit;

[TestClass]
public class ConfigBuilderTest
{
    [TestMethod]
    public void LayeredPrecedenceResolvesDefaultsTomlEnvAndCliInOrder()
    {
        var tempDir = CreateTempDir();

        try
        {
            var userToml = Path.Combine(tempDir, "User.toml");
            var exeToml = Path.Combine(tempDir, "Exe.toml");
            var explicitToml = Path.Combine(tempDir, "Override.toml");
            File.WriteAllText(userToml, "Verbose = true\nStartMap = \"m10\"\nMaxFps = 120\nSecretToken = \"from-user\"\n");
            File.WriteAllText(exeToml, "StartMap = \"m11\"\n");
            File.WriteAllText(explicitToml, "MaxFps = 144\n");

            var env = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["TESTGAME_MAX_FPS"] = "240",
                ["TESTGAME_START_MAP"] = "m12",
            };

            var result = new ConfigBuilder()
                .WithDescription("Test game")
                .WithEnvPrefix("TESTGAME")
                .WithEnvironment(env)
                .Add<TestRootConfig>()
                .Add<TestAppConfig>()
                .AddOptionalTomlFile(userToml, "user")
                .AddOptionalTomlFile(exeToml, "exe")
                .Build(["--config", explicitToml, "--start-map", "m18"]);

            Assert.IsNull(result.ErrorMessage);
            Assert.IsFalse(result.Handled);
            Assert.IsTrue(result.Get<TestRootConfig>().Verbose);
            var app = result.Get<TestAppConfig>();
            Assert.AreEqual("m18", app.StartMap);
            Assert.AreEqual(240, app.MaxFps);
            Assert.AreEqual("from-user", app.SecretToken);
            Assert.AreEqual(3, result.LoadedFiles.Count);

            var dump = result.FormatProvenanceDump();
            StringAssert.Contains(dump, "<redacted>");
            Assert.IsFalse(dump.Contains("from-user", StringComparison.Ordinal));
            StringAssert.Contains(dump, "[cli:--start-map]");
            StringAssert.Contains(dump, "[env:TESTGAME_MAX_FPS]");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void UnknownTomlKeyFailsFastWithFileAndKeyName()
    {
        var tempDir = CreateTempDir();

        try
        {
            var tomlPath = Path.Combine(tempDir, "Config.toml");
            File.WriteAllText(tomlPath, "BogusKey = 42\n");

            var result = new ConfigBuilder()
                .Add<TestAppConfig>()
                .AddOptionalTomlFile(tomlPath, "user")
                .Build([]);

            Assert.IsTrue(result.Handled);
            Assert.AreEqual(2, result.ExitCode);
            Assert.IsNotNull(result.ErrorMessage);
            StringAssert.Contains(result.ErrorMessage, "BogusKey");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void DynamicRootLayerRunsTwoPassResolution()
    {
        var tempDir = CreateTempDir();

        try
        {
            var dataRoot = Path.Combine(tempDir, "server-data");
            Directory.CreateDirectory(dataRoot);
            File.WriteAllText(Path.Combine(dataRoot, "Server.toml"), "MaxFps = 99\n");

            var result = new ConfigBuilder()
                .WithEnvPrefix("SRV")
                .WithEnvironment(new Dictionary<string, string?>())
                .Add<TestServerPathConfig>()
                .Add<TestAppConfig>()
                .AddDynamicTomlFile(r => r.Get<TestServerPathConfig>().RootPath, "Server.toml", "root-config")
                .Build(["--root-path", dataRoot]);

            Assert.IsNull(result.ErrorMessage);
            Assert.AreEqual(99, result.Get<TestAppConfig>().MaxFps);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void HelpAndDumpConfigReturnHandledZeroExit()
    {
        var help = new ConfigBuilder()
            .WithDescription("Sample app")
            .WithEnvPrefix("SAMPLE")
            .Add<TestAppConfig>()
            .Build(["--help"]);

        Assert.IsTrue(help.Handled);
        Assert.AreEqual(0, help.ExitCode);
        StringAssert.Contains(help.OutputText, "--start-map");
        StringAssert.Contains(help.OutputText, "SAMPLE_START_MAP");

        var dump = new ConfigBuilder()
            .WithEnvPrefix("SAMPLE")
            .WithEnvironment(new Dictionary<string, string?>())
            .Add<TestAppConfig>()
            .Build(["--dump-config"]);

        Assert.IsTrue(dump.Handled);
        Assert.AreEqual(0, dump.ExitCode);
        StringAssert.Contains(dump.OutputText, "StartMap");
    }

    [TestMethod]
    public void RootConfigHandlerResolvesScopedRecordsIntoOwningScopes()
    {
        var config = new ConfigBuilder()
            .WithEnvPrefix("SCOPE")
            .WithEnvironment(new Dictionary<string, string?>())
            .Add<TestRootConfig>()
            .Add<TestAppConfig>()
            .Build(["--start-map", "m15", "--verbose"]);

        var injector = new Injector();
        var root = injector.Scope<RootScope>();
        root.Handler(new RootConfigHandler(config));
        var app = root.Scope<TestAppScope>();

        Assert.IsTrue(root.Get<TestRootConfig>().Verbose);
        Assert.AreEqual("m15", app.Get<TestAppConfig>().StartMap);

        var overriddenApp = root.Scope<TestAppScope>();
        overriddenApp.Add(new TestAppConfig { StartMap = "custom" });
        Assert.AreEqual("custom", overriddenApp.Get<TestAppConfig>().StartMap);
    }

    [TestMethod]
    public void TomlConfigStoreRoundTripsCommentedPascalCaseToml()
    {
        var tempDir = CreateTempDir();

        try
        {
            var path = Path.Combine(tempDir, "Threading.toml");
            var header = new TomlConfigDocumentHeader(
                "Test Threading Configuration",
                ["Edit and restart to apply.", "Delete to restore defaults."],
                "valid Threading.toml values");
            var defaults = new TestSectionConfig { WorkerCount = 6, Mode = TestMode.Fast };

            var loaded = TomlConfigStore<TestSectionConfig>.LoadOrCreate(path, defaults, header, true);
            Assert.AreEqual(6, loaded.WorkerCount);
            Assert.IsTrue(File.Exists(path));

            var text = File.ReadAllText(path);
            Assert.IsFalse(text.Contains("[Threading]", StringComparison.Ordinal));
            StringAssert.Contains(text, "WorkerCount = 6");
            StringAssert.Contains(text, "# Reference: valid Threading.toml values");

            var reloaded = TomlConfigStore<TestSectionConfig>.LoadOrCreate(path, new(), header, false);
            Assert.AreEqual(6, reloaded.WorkerCount);
            Assert.AreEqual(TestMode.Fast, reloaded.Mode);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void SectionedRecordsNamespaceTomlEnvAndCliWithoutCollision()
    {
        var tempDir = CreateTempDir();

        try
        {
            var configPath = Path.Combine(tempDir, "Config.toml");
            File.WriteAllText(configPath, "[Audio]\nEnabled = true\n\n[Threading]\nEnabled = false\nWorkerCount = 8\n");

            var env = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["GAME_THREADING_ENABLED"] = "true",
            };

            var result = new ConfigBuilder()
                .WithEnvPrefix("GAME")
                .WithEnvironment(env)
                .Add<TestAudioSectionConfig>()
                .Add<TestSectionConfig>()
                .AddOptionalTomlFile(configPath, "config")
                .Build(["--audio-enabled", "false", "--threading-worker-count", "12"]);

            Assert.IsNull(result.ErrorMessage);
            Assert.IsFalse(result.Get<TestAudioSectionConfig>().Enabled);
            Assert.IsTrue(result.Get<TestSectionConfig>().Enabled);
            Assert.AreEqual(12, result.Get<TestSectionConfig>().WorkerCount);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void ScopedTomlFileReadsFlatKeysAndRejectsForeignKeys()
    {
        var tempDir = CreateTempDir();

        try
        {
            var threadingToml = Path.Combine(tempDir, "Threading.toml");
            var configToml = Path.Combine(tempDir, "Config.toml");
            File.WriteAllText(threadingToml, "WorkerCount = 6\nMode = \"Fast\"\n");
            File.WriteAllText(configToml, "Verbose = true\n\n[Threading]\nWorkerCount = 10\n");

            var layered = new ConfigBuilder()
                .WithEnvPrefix("SHROOM")
                .WithEnvironment(new Dictionary<string, string?>())
                .Add<TestRootConfig>()
                .AddOptionalTomlFileFor<TestSectionConfig>(threadingToml, "threading-config")
                .AddOptionalTomlFile(configToml, "user-config")
                .Build([]);

            Assert.IsNull(layered.ErrorMessage);
            Assert.IsTrue(layered.Get<TestRootConfig>().Verbose);
            Assert.AreEqual(10, layered.Get<TestSectionConfig>().WorkerCount);
            Assert.AreEqual(TestMode.Fast, layered.Get<TestSectionConfig>().Mode);

            var badThreadingToml = Path.Combine(tempDir, "BadThreading.toml");
            File.WriteAllText(badThreadingToml, "Verbose = true\n");

            var rejected = new ConfigBuilder()
                .Add<TestRootConfig>()
                .AddOptionalTomlFileFor<TestSectionConfig>(badThreadingToml, "threading-config")
                .Build([]);

            Assert.IsTrue(rejected.Handled);
            Assert.AreEqual(2, rejected.ExitCode);
            Assert.IsNotNull(rejected.ErrorMessage);
            StringAssert.Contains(rejected.ErrorMessage, "Verbose");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void DuplicateAliasesAndReservedCliOptionsFailFast()
    {
        var duplicateAlias = Assert.ThrowsExactly<InvalidOperationException>(static () =>
            new ConfigSchema([typeof(TestAliasConfigA), typeof(TestAliasConfigB)], "DUP"));
        StringAssert.Contains(duplicateAlias.Message, "-p");

        var reservedOption = Assert.ThrowsExactly<InvalidOperationException>(static () =>
            new ConfigSchema([typeof(TestReservedOptionConfig)], "RES"));
        StringAssert.Contains(reservedOption.Message, "--config");

        var reservedAlias = Assert.ThrowsExactly<InvalidOperationException>(static () =>
            new ConfigSchema([typeof(TestReservedAliasConfig)], "RES"));
        StringAssert.Contains(reservedAlias.Message, "-h");
    }

    [TestMethod]
    public void SteamVdfParsingAndCanonicalLaunchDirWorkPortably()
    {
        var tempDir = CreateTempDir();

        try
        {
            var vdf = "\"libraryfolders\"\n{\n  \"0\"\n  {\n    \"path\" \"/srv/steam-lib-one\"\n  }\n}\n";
            var folders = SteamLibraryLocator.ParseLibraryFoldersVdf(vdf);
            Assert.AreEqual(1, folders.Count);

            var acf = "\"AppState\"\n{\n  \"installdir\" \"DARK SOULS REMASTERED\"\n}\n";
            Assert.AreEqual("DARK SOULS REMASTERED", SteamLibraryLocator.ParseManifestInstallDir(acf));

            var releaseDir = Path.Combine(tempDir, "Release");
            var snapDir = Path.Combine(tempDir, "Release~0123456789abcdef");
            Directory.CreateDirectory(releaseDir);
            Directory.CreateDirectory(snapDir);
            Assert.AreEqual(releaseDir, GameUserPaths.ResolveCanonicalLaunchDirectory(snapDir));
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    private static string CreateTempDir()
    {
        var path = Path.Combine(Path.GetTempPath(), $"alvorkit-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    public enum TestMode
    {
        Balanced,
        Fast,
    }

    public class TestAppAttribute : InjectorAttribute;

    [TestApp]
    public class TestAppScope : InjectorScope<TestAppAttribute>;

    [Root]
    public record TestRootConfig
    {
        [ConfigOption("Enable verbose diagnostics.")]
        public bool Verbose { get; init; }
    }

    [TestApp]
    public record TestAppConfig
    {
        [ConfigOption("Map identifier to load at startup.")]
        public string StartMap { get; init; } = "m10";

        [ConfigOption("Maximum frame rate.")]
        public int MaxFps { get; init; } = 60;

        [ConfigOption("Secret credential token.", Secret = true)]
        public string? SecretToken { get; init; }
    }

    [Root]
    public record TestServerPathConfig
    {
        [ConfigOption("Server data directory.")]
        public string? RootPath { get; init; }
    }

    [ConfigSection("Threading")]
    public record TestSectionConfig
    {
        [ConfigOption("Enable background worker threading.")]
        public bool Enabled { get; init; } = true;

        [ConfigOption("Number of background worker threads.")]
        public int WorkerCount { get; init; } = 4;

        [ConfigOption("Execution scheduling mode.")]
        public TestMode Mode { get; init; } = TestMode.Balanced;
    }

    [ConfigSection("Audio")]
    public record TestAudioSectionConfig
    {
        [ConfigOption("Enable audio playback.")]
        public bool Enabled { get; init; } = true;
    }

    public record TestAliasConfigA
    {
        [ConfigOption("Server port.", Alias = "-p")]
        public int Port { get; init; } = 8080;
    }

    public record TestAliasConfigB
    {
        [ConfigOption("Profile name.", Alias = "p")]
        public string? Profile { get; init; }
    }

    public record TestReservedOptionConfig
    {
        [ConfigOption("Collides with built-in --config.")]
        public string? Config { get; init; }
    }

    public record TestReservedAliasConfig
    {
        [ConfigOption("Collides with built-in -h.", Alias = "-h")]
        public string? Host { get; init; }
    }
}
