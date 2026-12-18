namespace AlvorKit;

/// <summary>Entry points for standardized game <c>Package</c> and <c>PackageAndRun</c> scripts.</summary>
public static class GamePackager
{
    /// <summary>Auto-discovers the repository's primary desktop game and executes the <c>Package</c> CLI.</summary>
    public static int Package(string[] args)
    {
        var root = GamePackageFiles.FindRepositoryRoot();
        return Package(args, GamePackageSpec.Discover(root));
    }

    /// <summary>Executes the <c>Package</c> CLI for <paramref name="spec"/>.</summary>
    public static int Package(string[] args, GamePackageSpec spec)
    {
        var root = GamePackageFiles.FindRepositoryRoot();
        var runner = new GamePackageRunner(root, spec);
        var command = GamePackageCommandLine.CreatePackageCommand(spec, runner.Package);
        return Invoke(command, args);
    }

    /// <summary>Auto-discovers the repository's primary desktop game and executes <c>PackageAndRun</c>.</summary>
    public static int PackageAndRun(string[] args)
    {
        var root = GamePackageFiles.FindRepositoryRoot();
        var spec = GamePackageSpec.Discover(root);
        return PackageAndRun(args, spec, spec.Artifacts[0].Name);
    }

    /// <summary>Executes <c>PackageAndRun</c> for the primary artifact in <paramref name="spec"/>.</summary>
    public static int PackageAndRun(string[] args, GamePackageSpec spec) =>
        PackageAndRun(args, spec, spec.Artifacts[0].Name);

    /// <summary>Executes <c>PackageAndRun</c> targeting <paramref name="defaultArtifact"/> in <paramref name="spec"/>.</summary>
    public static int PackageAndRun(string[] args, GamePackageSpec spec, string defaultArtifact)
    {
        var root = GamePackageFiles.FindRepositoryRoot();
        var runner = new GamePackageRunner(root, spec);
        var (scriptArgs, forwardedArgs) = GamePackageCommandLine.SplitForwardedArguments(args);
        var command = GamePackageCommandLine.CreatePackageAndRunCommand(spec, defaultArtifact, forwardedArgs, runner.PackageAndRun);
        return Invoke(command, scriptArgs);
    }

    private static int Invoke(RootCommand command, string[] args)
    {
        try
        {
            return command.Parse(args).Invoke();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }
}
