namespace AlvorKit;

/// <summary>Builds <c>System.CommandLine</c> roots and option parsers for <c>Package</c> and <c>PackageAndRun</c>.</summary>
internal static class GamePackageCommandLine
{
    /// <summary>Splits CLI arguments at the first <c>--</c> separator into script options and forwarded executable arguments.</summary>
    internal static (string[] ScriptArgs, string[] ForwardedArgs) SplitForwardedArguments(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            // portable-cli-allow: splits forwarded game arguments after '--' before System.CommandLine parsing
            if (args[i] == "--")
                return (args[..i], args[(i + 1)..]);
        }

        return (args, []);
    }

    /// <summary>Creates the <see cref="RootCommand"/> for a game's <c>Package</c> CLI.</summary>
    internal static RootCommand CreatePackageCommand(GamePackageSpec spec, Func<GamePackageOptions, int> execute)
    {
        var ridOption = new Option<string[]>("--rid", "-r") { Description = "Target runtime identifiers to publish." };
        var currentOption = new Option<bool>("--current") { Description = "Publish only for the current host platform." };
        var artifactOption = new Option<string[]>("--artifact", "-a") { Description = "Artifact names to publish." };
        var outputOption = new Option<string?>("--output", "-o") { Description = "Output root directory (defaults to <repo>/dist)." };
        var archiveOption = new Option<bool>("--archive") { Description = "Create distributable .zip / .tar.gz archives." };
        var verifyOption = new Option<bool>("--verify")
        {
            Description = "Verify packaged output contains no undeclared loose files.",
            DefaultValueFactory = _ => true,
        };
        var noCleanOption = new Option<bool>("--no-clean") { Description = "Keep existing unrelated directories in the output root." };
        var stripOption = new Option<bool>("--strip-symbols") { Description = "Omit debug symbols (DebugType=None) instead of embedding." };
        var verboseOption = new Option<bool>("--verbose", "-v") { Description = "Show full dotnet build and publish output." };

        var root = new RootCommand($"Package distributable release artifacts for {spec.GameName}.")
        {
            ridOption,
            currentOption,
            artifactOption,
            outputOption,
            archiveOption,
            verifyOption,
            noCleanOption,
            stripOption,
            verboseOption,
        };

        root.SetAction(parseResult =>
        {
            var options = new GamePackageOptions(
                parseResult.GetValue(ridOption) ?? [],
                parseResult.GetValue(currentOption),
                parseResult.GetValue(artifactOption) ?? [],
                parseResult.GetValue(outputOption),
                parseResult.GetValue(archiveOption),
                parseResult.GetValue(verifyOption),
                parseResult.GetValue(noCleanOption),
                parseResult.GetValue(stripOption),
                parseResult.GetValue(verboseOption));
            return execute(options);
        });

        return root;
    }

    /// <summary>Creates the <see cref="RootCommand"/> for a game's <c>PackageAndRun</c> CLI.</summary>
    internal static RootCommand CreatePackageAndRunCommand(
        GamePackageSpec spec,
        string defaultArtifact,
        string[] forwardedArgs,
        Func<GamePackageRunOptions, int> execute)
    {
        var artifactOption = new Option<string>("--artifact", "-a")
        {
            Description = "Artifact name to package and run.",
            DefaultValueFactory = _ => defaultArtifact,
        };
        var outputOption = new Option<string?>("--output", "-o") { Description = "Package output root directory (defaults to <repo>/dist)." };
        var verifyOption = new Option<bool>("--verify")
        {
            Description = "Verify packaged output contains no undeclared loose files.",
            DefaultValueFactory = _ => true,
        };
        var detachOption = new Option<bool>("--detach") { Description = "Return immediately after launching the packaged executable." };
        var verboseOption = new Option<bool>("--verbose", "-v") { Description = "Show full dotnet build and publish output." };

        var root = new RootCommand($"Package {spec.GameName} for the current platform and run it in a clean standalone environment.")
        {
            artifactOption,
            outputOption,
            verifyOption,
            detachOption,
            verboseOption,
        };

        root.SetAction(parseResult =>
        {
            var options = new GamePackageRunOptions(
                parseResult.GetValue(artifactOption) ?? defaultArtifact,
                parseResult.GetValue(outputOption),
                parseResult.GetValue(verifyOption),
                parseResult.GetValue(detachOption),
                parseResult.GetValue(verboseOption),
                forwardedArgs);
            return execute(options);
        });

        return root;
    }
}
