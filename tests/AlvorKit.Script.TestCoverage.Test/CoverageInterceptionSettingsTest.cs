namespace AlvorKit;

/// <summary>Tests coverage-specific Interception settings and child argument routing.</summary>
[TestClass]
public sealed class CoverageInterceptionSettingsTest
{
    private static readonly string TestRoot = Path.Combine(Path.GetTempPath(), "alvor-coverage-test");

    /// <summary>The default allowlist includes measured sources and selected test assemblies.</summary>
    [TestMethod]
    public void DefaultModules_IncludesMeasuredSourceAndTestModules()
    {
        var modules = CoverageInterceptionSettings.DefaultModules(
            ["Game", "Core", "Game"],
            [
                Path.Combine("repo", "tests", "Game.Test", "Game.Test.csproj"),
                Path.Combine("repo", "tests", "Core.Test", "Core.Test.csproj")
            ]);

        CollectionAssert.AreEqual(
            new[] { "Core", "Core.Test", "Game", "Game.Test" },
            modules.ToArray());
    }

    /// <summary>The settings file exists only while the profiled child delegate is active.</summary>
    [TestMethod]
    public async Task RunTestAsync_WritesSettingsAndCleansTemporaryDirectory()
    {
        var settings = new CoverageInterceptionSettings(
            Path.Combine(TestRoot, "native", "AlvorKit.Interception.Profiler.Native.dll"),
            ["Game", "Game.Test"]);
        string? capturedPath = null;

        var result = await settings.RunTestAsync(
            path =>
            {
                capturedPath = path;
                Assert.IsTrue(File.Exists(path));
                var document = XDocument.Load(path);
                var environment = document
                    .Root!
                    .Element("RunConfiguration")!
                    .Element("EnvironmentVariables")!;
                Assert.AreEqual(
                    "Game;Game.Test",
                    environment
                        .Element("ALVORKIT_INTERCEPTION_MODULES")!
                        .Value);
                return Task.FromResult(new ProcessResult(7, "child-output"));
            });

        Assert.AreEqual(7, result.ExitCode);
        Assert.AreEqual("child-output", result.Output);
        Assert.IsNotNull(capturedPath);
        Assert.IsFalse(File.Exists(capturedPath));
        Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(capturedPath)));
    }

    /// <summary>Only dotnet test arguments receive the temporary VSTest settings path.</summary>
    [TestMethod]
    public void TestProjectArguments_SettingsAppearOnlyOnTestCommand()
    {
        var repoRoot = Path.Combine(TestRoot, "repo");
        var projectPath = Path.Combine(repoRoot, "tests", "Game.Test.csproj");
        var coverageDir = Path.Combine(TestRoot, "out", "coverage");
        var outDir = Path.Combine(TestRoot, "out");
        var settingsPath = Path.Combine(TestRoot, "temp", "interception.runsettings");
        var runner = new TestProjectRunner(
            repoRoot,
            CoverageOptions.Parse(["--interception"]),
            ["Game"]);
        var build = runner.BuildBuildArguments(projectPath);
        var test = runner.BuildTestArguments(
            projectPath,
            coverageDir,
            outDir,
            noBuild: false,
            settingsPath: settingsPath);

        CollectionAssert.DoesNotContain(build.ToArray(), "--settings");
        var settingsIndex = test.ToList().IndexOf("--settings");
        Assert.IsTrue(settingsIndex >= 0);
        Assert.AreEqual(
            settingsPath,
            test[settingsIndex + 1]);
    }
}
