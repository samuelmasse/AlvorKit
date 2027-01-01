namespace AlvorKit;

/// <summary>Tests packaging specs, environment scrubbing, loose-file verification, payload copying, and archives.</summary>
[TestClass]
public class GamePackageTest
{
    // portable-path-allow: synthetic Windows environment path fixture
    private const string SyntheticWinRoot = @"C:\";

    /// <summary>Scrubs dev, dotnet, AlvorKit, and game env vars while preserving essential OS baseline variables.</summary>
    [TestMethod]
    public void BuildCleanBaselineStripsDevAndGameVariables()
    {
        const string systemPath = SyntheticWinRoot + @"Windows\System32";
        const string userProfile = SyntheticWinRoot + @"Users\Player";
        const string localAppData = SyntheticWinRoot + @"Users\Player\AppData\Local";
        var source = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PATH"] = systemPath,
            ["USERPROFILE"] = userProfile,
            ["LOCALAPPDATA"] = localAppData,
            ["DOTNET_ROOT"] = SyntheticWinRoot + "dotnet",
            ["ALVORKIT_WINDOWING_AGENT"] = "1",
            ["SOULSRE_DSR_PATH"] = SyntheticWinRoot + "DSR",
            ["MSBUILD_EXE_PATH"] = SyntheticWinRoot + "msbuild",
        };

        var clean = GamePackageEnvironment.BuildCleanBaseline(source, true);

        Assert.HasCount(3, clean);
        Assert.AreEqual(systemPath, clean["PATH"]);
        Assert.AreEqual(userProfile, clean["USERPROFILE"]);
        Assert.AreEqual(localAppData, clean["LOCALAPPDATA"]);
        Assert.IsFalse(clean.ContainsKey("DOTNET_ROOT"));
        Assert.IsFalse(clean.ContainsKey("ALVORKIT_WINDOWING_AGENT"));
        Assert.IsFalse(clean.ContainsKey("SOULSRE_DSR_PATH"));
    }

    /// <summary>Preserves desktop session variables on Unix while stripping dev overrides.</summary>
    [TestMethod]
    public void BuildCleanBaselinePreservesUnixSessionVariables()
    {
        var source = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = "/home/player",
            ["DISPLAY"] = ":0",
            ["WAYLAND_DISPLAY"] = "wayland-0",
            ["XDG_RUNTIME_DIR"] = "/run/user/1000",
            ["DOTNET_CLI_HOME"] = "/tmp/dotnet",
            ["ALVORKIT_AUDIO_SILENT"] = "1",
        };

        var clean = GamePackageEnvironment.BuildCleanBaseline(source, false);

        Assert.HasCount(4, clean);
        Assert.AreEqual("/home/player", clean["HOME"]);
        Assert.AreEqual(":0", clean["DISPLAY"]);
        Assert.IsFalse(clean.ContainsKey("DOTNET_CLI_HOME"));
        Assert.IsFalse(clean.ContainsKey("ALVORKIT_AUDIO_SILENT"));
    }

    /// <summary>Splits forwarded executable arguments at the first double-dash separator.</summary>
    [TestMethod]
    public void SplitForwardedArgumentsSeparatesScriptAndChildArguments()
    {
        var (scriptArgs, forwardedArgs) = GamePackageCommandLine.SplitForwardedArguments(
            ["--artifact", "CraftdigServer", "--", "--PublicServer", "true"]);

        CollectionAssert.AreEqual(new[] { "--artifact", "CraftdigServer" }, scriptArgs);
        CollectionAssert.AreEqual(new[] { "--PublicServer", "true" }, forwardedArgs);
    }

    /// <summary>Rejects missing executables and undeclared loose sidecar files during verification.</summary>
    [TestMethod]
    public void VerifierDetectsMissingExecutableAndUnexpectedLooseFiles()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Packaging");
        workspace.Write("out/Demo.exe", "exe");
        workspace.Write("out/Demo.pdb", "pdb");
        workspace.Write("out/Audio/Laser.wav", "wav");
        workspace.Write("out/Load.txt", "Native");

        var violations = GamePackageVerifier.Verify(
            Path.Combine(workspace.Root, "out"),
            "Demo.exe",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Load.txt" });

        Assert.HasCount(2, violations);
        Assert.IsTrue(violations.Any(v => v.Contains("Audio/Laser.wav", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.Contains("Demo.pdb", StringComparison.Ordinal)));
    }

    /// <summary>Copies declared base resources, mods, manifests, and Load.txt while honoring excluded resource dirs.</summary>
    [TestMethod]
    public void PayloadCopiesDeclaredModsAndExcludesIgnoredSubdirectories()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Packaging");
        workspace.Write("res/Demo/Fonts/Font.ttf", "font");
        workspace.Write("bin/Demo.Native/Release/Demo.Native.dll", "dll");
        workspace.Write("res/Demo.Native/Shaders/World.glsl", "glsl");
        workspace.Write("res/Demo.Native/Local/Retail.png", "secret");
        var outDir = workspace.CreateDirectory("dist");
        var mod = GameModSpec.MultiAssembly(
            "Native",
            ["src/Demo.Native/Demo.Native.csproj"],
            ["Demo.Native"],
            "res/Demo.Native",
            "res",
            ["Local"]);
        var artifact = GameArtifactSpec.Desktop("Demo", "src/Demo/Demo.csproj") with
        {
            ResourceDirectory = "res/Demo",
            Mods = [mod],
        };

        var expected = GamePackagePayload.Copy(workspace.Root, artifact, "win-x64", outDir);

        Assert.IsTrue(File.Exists(Path.Combine(outDir, "Fonts", "Font.ttf")));
        Assert.IsTrue(File.Exists(Path.Combine(outDir, "Mods", "Native", "Demo.Native.dll")));
        Assert.IsTrue(File.Exists(Path.Combine(outDir, "Mods", "Native", "res", "Shaders", "World.glsl")));
        Assert.IsFalse(File.Exists(Path.Combine(outDir, "Mods", "Native", "res", "Local", "Retail.png")));
        Assert.AreEqual("Native", File.ReadAllText(Path.Combine(outDir, "Load.txt")).Trim());
        Assert.Contains("Load.txt", expected);
        Assert.Contains("Fonts/Font.ttf", expected);
        Assert.Contains("Mods/Native/Demo.Native.dll", expected);
    }

    /// <summary>Copies runtime-independent extra files for every RID and filters runtime-specific extra files per target RID.</summary>
    [TestMethod]
    public void PayloadCopiesSharedAndMatchingRuntimeExtraFilesOnly()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Packaging.PerRid");
        workspace.Write("licenses/THIRD-PARTY-NOTICES.txt", "notices");
        workspace.Write("out/sim/win-x64/Urist.Sim.dll", "win-x64-bin");
        var artifact = GameArtifactSpec.Desktop("Urist", "src/Urist/Urist.csproj") with
        {
            Runtimes = ["win-x64", "linux-x64", "osx-arm64", "osx-x64"],
            ExtraFiles =
            [
                new("licenses/THIRD-PARTY-NOTICES.txt", "licenses/THIRD-PARTY-NOTICES.txt"),
                new("out/sim/win-x64/Urist.Sim.dll", "Urist.Sim.dll", "win-x64"),
                new("out/sim/linux-x64/libUrist.Sim.so", "libUrist.Sim.so", "linux-x64"),
                new("out/sim/osx-arm64/libUrist.Sim.dylib", "libUrist.Sim.dylib", "osx-arm64"),
                new("out/sim/osx-x64/libUrist.Sim.dylib", "libUrist.Sim.dylib", "osx-x64"),
            ],
        };

        // Other RID binaries do not exist on disk yet; win-x64 copy must skip them cleanly.
        var winOut = workspace.CreateDirectory("dist/win-x64/Urist");
        File.WriteAllText(Path.Combine(winOut, "Urist.exe"), "exe");
        var winExpected = GamePackagePayload.Copy(workspace.Root, artifact, "win-x64", winOut);

        Assert.AreEqual("win-x64-bin", File.ReadAllText(Path.Combine(winOut, "Urist.Sim.dll")));
        Assert.IsTrue(File.Exists(Path.Combine(winOut, "licenses", "THIRD-PARTY-NOTICES.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(winOut, "libUrist.Sim.so")));
        Assert.IsFalse(File.Exists(Path.Combine(winOut, "libUrist.Sim.dylib")));
        Assert.HasCount(2, winExpected);
        Assert.Contains("Urist.Sim.dll", winExpected);
        Assert.Contains("licenses/THIRD-PARTY-NOTICES.txt", winExpected);
        Assert.IsEmpty(GamePackageVerifier.Verify(winOut, "Urist.exe", winExpected));

        // Verify linux-x64, osx-arm64 (case-insensitive RID), and osx-x64 each get their own binary.
        workspace.Write("out/sim/linux-x64/libUrist.Sim.so", "linux-x64-bin");
        workspace.Write("out/sim/osx-arm64/libUrist.Sim.dylib", "osx-arm64-bin");
        workspace.Write("out/sim/osx-x64/libUrist.Sim.dylib", "osx-x64-bin");

        var linuxOut = workspace.CreateDirectory("dist/linux-x64/Urist");
        File.WriteAllText(Path.Combine(linuxOut, "Urist"), "elf");
        var linuxExpected = GamePackagePayload.Copy(workspace.Root, artifact, "linux-x64", linuxOut);
        Assert.AreEqual("linux-x64-bin", File.ReadAllText(Path.Combine(linuxOut, "libUrist.Sim.so")));
        Assert.IsFalse(File.Exists(Path.Combine(linuxOut, "Urist.Sim.dll")));
        Assert.IsEmpty(GamePackageVerifier.Verify(linuxOut, "Urist", linuxExpected));

        var osxArmOut = workspace.CreateDirectory("dist/osx-arm64/Urist");
        File.WriteAllText(Path.Combine(osxArmOut, "Urist"), "macho-arm64");
        var osxArmExpected = GamePackagePayload.Copy(workspace.Root, artifact, "OSX-ARM64", osxArmOut);
        Assert.AreEqual("osx-arm64-bin", File.ReadAllText(Path.Combine(osxArmOut, "libUrist.Sim.dylib")));
        Assert.IsFalse(File.Exists(Path.Combine(osxArmOut, "Urist.Sim.dll")));
        Assert.IsEmpty(GamePackageVerifier.Verify(osxArmOut, "Urist", osxArmExpected));

        var osxX64Out = workspace.CreateDirectory("dist/osx-x64/Urist");
        File.WriteAllText(Path.Combine(osxX64Out, "Urist"), "macho-x64");
        var osxX64Expected = GamePackagePayload.Copy(workspace.Root, artifact, "osx-x64", osxX64Out);
        Assert.AreEqual("osx-x64-bin", File.ReadAllText(Path.Combine(osxX64Out, "libUrist.Sim.dylib")));
        Assert.IsEmpty(GamePackageVerifier.Verify(osxX64Out, "Urist", osxX64Expected));
    }

    /// <summary>Creates tar.gz archives with executable Unix permissions on the main binary.</summary>
    [TestMethod]
    public void ArchiveWritesExecutableUnixModeForLinuxTarGz()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Packaging");
        workspace.Write("out/Demo", "elf");
        workspace.Write("out/Load.txt", "Native");
        var outDir = Path.Combine(workspace.Root, "out");
        var archiveDir = Path.Combine(workspace.Root, "archives");

        var tarPath = GamePackageArchive.Create(outDir, archiveDir, "Demo", "linux-x64", "Demo");

        Assert.IsTrue(File.Exists(tarPath));
        using var file = File.OpenRead(tarPath);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new TarReader(gzip);
        var modes = new Dictionary<string, UnixFileMode>();

        while (reader.GetNextEntry() is { } entry)
            modes[entry.Name] = entry.Mode;

        Assert.IsTrue(modes["Demo/Demo"].HasFlag(UnixFileMode.UserExecute));
        Assert.IsFalse(modes["Demo/Load.txt"].HasFlag(UnixFileMode.UserExecute));
    }

    /// <summary>Discovers a standard desktop game project from a repository checkout.</summary>
    [TestMethod]
    public void DiscoverFindsSingleDesktopGameProject()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Packaging");
        workspace.Write(
            "src/SpaceGame/SpaceGame.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>"
            + "<ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Engine.Loop\\AlvorKit.Engine.Loop.csproj\" />"
            + "</ItemGroup></Project>");

        var spec = GamePackageSpec.Discover(workspace.Root);

        Assert.AreEqual("SpaceGame", spec.GameName);
        Assert.HasCount(1, spec.Artifacts);
        Assert.AreEqual("src/SpaceGame/SpaceGame.csproj", spec.Artifacts[0].ProjectPath);
    }

    /// <summary>Isolates per-RID publish intermediates so packaging restores never overwrite dev obj files.</summary>
    [TestMethod]
    public void BuildPublishArgsIsolatesIntermediateSubdirPerRuntime()
    {
        var artifact = GameArtifactSpec.Desktop("Demo", "src/Demo/Demo.csproj");
        var options = new GamePackageOptions(["osx-arm64"], false, [], null, false, true, false, false, false);

        var args = GamePackageRunner.BuildPublishArgs("src/Demo/Demo.csproj", artifact, "osx-arm64", "dist/osx-arm64/Demo", options);

        Assert.Contains("-p:AlvorIntermediateSubdir=publish-osx-arm64", args);
        Assert.Contains("--self-contained", args);
        Assert.Contains("osx-arm64", args);
        Assert.Contains("--verbosity", args);
    }
}
