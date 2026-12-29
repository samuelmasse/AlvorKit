namespace AlvorKit;

/// <summary>Verifies <c>ConfigBuilder.BindCommand</c> subcommands, precedence, <c>--config</c>, <c>--dump-config</c>, and errors.</summary>
[TestClass]
public class ConfigCommandTest
{
    /// <summary>Verifies async <c>ConfigBuilder.BindCommand</c> layers TOML, env, and CLI across multiple subcommands.</summary>
    [TestMethod]
    public async Task BindCommandAsyncResolvesSubcommandsAndLayeredPrecedence()
    {
        var tempDir = CreateTempDir();

        try
        {
            var baseToml = Path.Combine(tempDir, "Base.toml");
            var explicitToml = Path.Combine(tempDir, "Override.toml");
            File.WriteAllText(baseToml, "Host = \"base.local\"\nPort = 8081\nWorkers = 2\n");
            File.WriteAllText(explicitToml, "Port = 9000\nWorkers = 6\n");

            var env = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["TOOL_WORKERS"] = "10",
            };

            ServeConfig? capturedServe = null;
            InspectConfig? capturedInspect = null;

            var serve = new Command("serve", "Run server");
            new ConfigBuilder()
                .WithEnvPrefix("TOOL")
                .WithEnvironment(env)
                .Add<ServeConfig>()
                .AddOptionalTomlFile(baseToml, "base")
                .BindCommand(serve, (resolved, _) =>
                {
                    capturedServe = resolved.Get<ServeConfig>();
                    return Task.FromResult(0);
                });

            var inspect = new Command("inspect", "Inspect target");
            new ConfigBuilder()
                .WithEnvPrefix("TOOL")
                .WithEnvironment(env)
                .Add<InspectConfig>()
                .BindCommand(inspect, (resolved, _) =>
                {
                    capturedInspect = resolved.Get<InspectConfig>();
                    return Task.FromResult(0);
                });

            var root = new RootCommand("Multi-subcommand test CLI");
            root.Subcommands.Add(serve);
            root.Subcommands.Add(inspect);

            var serveExit = await root.Parse(["serve", "--config", explicitToml, "--host", "cli.local"]).InvokeAsync();
            Assert.AreEqual(0, serveExit);
            Assert.IsNotNull(capturedServe);
            Assert.AreEqual("cli.local", capturedServe.Host);
            Assert.AreEqual(9000, capturedServe.Port);
            Assert.AreEqual(10, capturedServe.Workers);

            var inspectExit = await root.Parse(["inspect", "demo-target", "--verbose"]).InvokeAsync();
            Assert.AreEqual(0, inspectExit);
            Assert.IsNotNull(capturedInspect);
            Assert.AreEqual("demo-target", capturedInspect.Target);
            Assert.IsTrue(capturedInspect.Verbose);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    /// <summary>Verifies synchronous <c>ConfigBuilder.BindCommand</c> and <c>--dump-config</c> output.</summary>
    [TestMethod]
    public void BindCommandSyncResolvesAndHandlesDumpConfig()
    {
        var tempDir = CreateTempDir();

        try
        {
            var tomlPath = Path.Combine(tempDir, "Config.toml");
            File.WriteAllText(tomlPath, "Port = 7070\n");

            ServeConfig? captured = null;
            var serve = new Command("serve", "Run server");
            new ConfigBuilder()
                .WithEnvPrefix("SYNC")
                .WithEnvironment(new Dictionary<string, string?>())
                .Add<ServeConfig>()
                .AddOptionalTomlFile(tomlPath, "base")
                .BindCommand(serve, resolved =>
                {
                    captured = resolved.Get<ServeConfig>();
                    return 0;
                });

            var root = new RootCommand("Sync test root");
            root.Subcommands.Add(serve);

            var runExit = root.Parse(["serve", "--workers", "8"]).Invoke();
            Assert.AreEqual(0, runExit);
            Assert.IsNotNull(captured);
            Assert.AreEqual(7070, captured.Port);
            Assert.AreEqual(8, captured.Workers);

            var outWriter = new StringWriter();
            var errWriter = new StringWriter();
            var dumpExit = root.Parse(["serve", "--dump-config"]).Invoke(new InvocationConfiguration
            {
                Output = outWriter,
                Error = errWriter,
            });
            Assert.AreEqual(0, dumpExit);
            StringAssert.Contains(outWriter.ToString(), "Port = 7070");
            StringAssert.Contains(outWriter.ToString(), "[toml:");
            Assert.AreEqual(string.Empty, errWriter.ToString());
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    /// <summary>Verifies <c>ConfigBuilder.BindCommand</c> reports missing <c>--config</c>, bad types, and unknown TOML keys.</summary>
    [TestMethod]
    public async Task BindCommandReportsConfigAndParseErrorsWithNonZeroExit()
    {
        var tempDir = CreateTempDir();

        try
        {
            var badToml = Path.Combine(tempDir, "Bad.toml");
            File.WriteAllText(badToml, "UnknownKey = 123\n");
            var missingToml = Path.Combine(tempDir, "Missing.toml");

            var invoked = false;
            var serve = new Command("serve", "Run server");
            new ConfigBuilder()
                .WithEnvPrefix("ERR")
                .WithEnvironment(new Dictionary<string, string?>())
                .Add<ServeConfig>()
                .BindCommand(serve, (_, _) =>
                {
                    invoked = true;
                    return Task.FromResult(0);
                });

            var root = new RootCommand("Error test root");
            root.Subcommands.Add(serve);

            var missingErr = new StringWriter();
            var missingExit = await root.Parse(["serve", "--config", missingToml]).InvokeAsync(new InvocationConfiguration
            {
                Output = new StringWriter(),
                Error = missingErr,
            });
            Assert.AreEqual(2, missingExit);
            Assert.IsFalse(invoked);
            StringAssert.Contains(missingErr.ToString(), "Configuration file not found");

            var badTypeErr = new StringWriter();
            var badTypeExit = await root.Parse(["serve", "--port", "not-a-number"]).InvokeAsync(new InvocationConfiguration
            {
                Output = new StringWriter(),
                Error = badTypeErr,
            });
            Assert.AreEqual(2, badTypeExit);
            Assert.IsFalse(invoked);
            StringAssert.Contains(badTypeErr.ToString(), "--port");

            var unknownKeyErr = new StringWriter();
            var unknownKeyExit = await root.Parse(["serve", "--config", badToml]).InvokeAsync(new InvocationConfiguration
            {
                Output = new StringWriter(),
                Error = unknownKeyErr,
            });
            Assert.AreEqual(2, unknownKeyExit);
            Assert.IsFalse(invoked);
            StringAssert.Contains(unknownKeyErr.ToString(), "UnknownKey");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    /// <summary>Verifies <c>ConfigBuilder.BindCommand</c> surfaces subcommand <c>--help</c> with env hints.</summary>
    [TestMethod]
    public async Task BindCommandRendersSubcommandHelpWithEnvAnnotations()
    {
        var serve = new Command("serve", "Run server");
        new ConfigBuilder()
            .WithEnvPrefix("HELP")
            .WithEnvironment(new Dictionary<string, string?>())
            .Add<ServeConfig>()
            .BindCommand(serve, (_, _) => Task.FromResult(0));

        var root = new RootCommand("Help root");
        root.Subcommands.Add(serve);

        var outWriter = new StringWriter();
        var exit = await root.Parse(["serve", "--help"]).InvokeAsync(new InvocationConfiguration
        {
            Output = outWriter,
            Error = new StringWriter(),
        });

        Assert.AreEqual(0, exit);
        var text = outWriter.ToString();
        StringAssert.Contains(text, "--port");
        StringAssert.Contains(text, "HELP_PORT");
        StringAssert.Contains(text, "--config");
        StringAssert.Contains(text, "--dump-config");
    }

    private static string CreateTempDir()
    {
        var path = Path.Combine(Path.GetTempPath(), $"alvorkit-cmd-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Sample subcommand configuration record with scalar options.</summary>
    public record ServeConfig
    {
        /// <summary>Gets the bind host name.</summary>
        [ConfigOption("Bind host name.")]
        public string Host { get; init; } = "localhost";

        /// <summary>Gets the listen port.</summary>
        [ConfigOption("TCP listen port.", Alias = "-p")]
        public int Port { get; init; } = 8080;

        /// <summary>Gets the worker count.</summary>
        [ConfigOption("Background worker count.")]
        public int Workers { get; init; } = 4;
    }

    /// <summary>Sample subcommand configuration record with a positional argument and boolean flag.</summary>
    public record InspectConfig
    {
        /// <summary>Gets the target identifier.</summary>
        [ConfigArgument("Target identifier.", Order = 0)]
        public string? Target { get; init; }

        /// <summary>Gets whether verbose inspection output is enabled.</summary>
        [ConfigOption("Emit verbose inspection output.")]
        public bool Verbose { get; init; }
    }
}
