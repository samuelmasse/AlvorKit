namespace AlvorKit;

/// <summary>Executes build, publish, verification, archiving, and clean-environment execution for game packages.</summary>
internal class GamePackageRunner(string repositoryRoot, GamePackageSpec spec)
{
    private readonly string repositoryRoot = Path.GetFullPath(repositoryRoot);

    /// <summary>Packages all selected artifacts and runtimes and returns the process exit code.</summary>
    internal int Package(GamePackageOptions options)
    {
        var artifacts = SelectArtifacts(options.Artifacts);
        var distRoot = ResolveOutputRoot(options.OutputDirectory);
        var cleanAll = !options.NoClean && options.Runtimes.Count == 0 && !options.CurrentOnly && options.Artifacts.Count == 0;

        if (cleanAll && Directory.Exists(distRoot))
        {
            Console.WriteLine($"Cleaning {distRoot}");
            Directory.Delete(distRoot, recursive: true);
        }

        BuildSharedMods(artifacts, options.Verbose);
        var outputs = new List<(string ExePath, string? ArchivePath)>();

        foreach (var artifact in artifacts)
        {
            var runtimes = SelectRuntimes(artifact, options);

            foreach (var runtime in runtimes)
                outputs.Add(PublishArtifact(artifact, runtime, distRoot, options));
        }

        Console.WriteLine($"Packaged {spec.GameName}:");

        foreach (var (exePath, archivePath) in outputs)
        {
            var sizeMb = File.Exists(exePath) ? new FileInfo(exePath).Length / (1024.0 * 1024.0) : 0.0;
            Console.WriteLine($"  -> {exePath} ({sizeMb:F1} MB)");

            if (archivePath != null)
            {
                var archiveMb = new FileInfo(archivePath).Length / (1024.0 * 1024.0);
                Console.WriteLine($"     archive: {archivePath} ({archiveMb:F1} MB)");
            }
        }

        return 0;
    }

    /// <summary>Packages the selected artifact for the current host platform, stages it outside Git, and runs it cleanly.</summary>
    internal int PackageAndRun(GamePackageRunOptions options)
    {
        var artifact = SelectSingleArtifact(options.Artifact);
        var runtime = GamePackageRuntimes.CurrentHost();
        var distRoot = ResolveOutputRoot(options.OutputDirectory);
        var packageOptions = new GamePackageOptions(
            [runtime],
            true,
            [artifact.Name],
            distRoot,
            false,
            options.Verify,
            true,
            false,
            options.Verbose);

        BuildSharedMods([artifact], options.Verbose);
        var (publishedExe, _) = PublishArtifact(artifact, runtime, distRoot, packageOptions);
        var publishedDir = Path.GetDirectoryName(publishedExe)!;
        var stagedDir = GamePackageFiles.StageForRun(publishedDir, artifact.Name);
        var stagedExe = Path.Combine(stagedDir, Path.GetFileName(publishedExe));

        Console.WriteLine($"Staged outside repository: {stagedDir}");
        Console.WriteLine($"Launching standalone: {stagedExe}");

        var startInfo = new ProcessStartInfo(stagedExe)
        {
            WorkingDirectory = stagedDir,
            UseShellExecute = false,
        };
        GamePackageEnvironment.ApplyCleanEnvironment(startInfo);

        foreach (var arg in options.ForwardedArguments)
            startInfo.ArgumentList.Add(arg);

        var stopwatch = Stopwatch.StartNew();
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to launch '{stagedExe}'.");

        if (options.Detach)
        {
            Console.WriteLine($"Started PID {process.Id} (detached).");
            return 0;
        }

        process.WaitForExit();
        stopwatch.Stop();
        Console.WriteLine($"Exited with code {process.ExitCode} after {stopwatch.Elapsed.TotalSeconds:F2}s.");
        return process.ExitCode;
    }

    /// <summary>Builds the <c>dotnet publish</c> arguments with an isolated per-RID intermediate subdirectory.</summary>
    internal static List<string> BuildPublishArgs(
        string projectPath, GameArtifactSpec artifact, string runtime, string outputDir, GamePackageOptions options)
    {
        var stripSymbols = options.StripSymbols || artifact.StripSymbols;
        var args = new List<string>
        {
            "publish", projectPath, "-c", "Release", "-r", runtime, "--self-contained", "true",
            "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
            $"-p:EnableCompressionInSingleFile={(artifact.CompressSingleFile ? "true" : "false")}",
            "-p:PublishDocumentationFiles=false", $"-p:DebugType={(stripSymbols ? "None" : "embedded")}",
            $"-p:AlvorIntermediateSubdir=publish-{runtime}", "-o", outputDir, "--nologo",
        };

        if (!options.Verbose)
            args.AddRange(["--verbosity", "quiet"]);

        return args;
    }

    private string ResolveOutputRoot(string? outputOverride) =>
        string.IsNullOrWhiteSpace(outputOverride) ? Path.Combine(repositoryRoot, "dist") : Path.GetFullPath(outputOverride);

    private IReadOnlyList<GameArtifactSpec> SelectArtifacts(IReadOnlyList<string> requested)
    {
        if (requested.Count == 0)
            return spec.Artifacts;

        var selected = new List<GameArtifactSpec>(requested.Count);

        foreach (var name in requested)
            selected.Add(SelectSingleArtifact(name));

        return selected;
    }

    private GameArtifactSpec SelectSingleArtifact(string name)
    {
        foreach (var artifact in spec.Artifacts)
        {
            if (string.Equals(artifact.Name, name, StringComparison.OrdinalIgnoreCase))
                return artifact;
        }

        var available = string.Join(", ", spec.Artifacts.Select(a => a.Name));
        throw new ArgumentException($"Unknown artifact '{name}'. Available artifacts: {available}.");
    }

    private static IReadOnlyList<string> SelectRuntimes(GameArtifactSpec artifact, GamePackageOptions options)
    {
        if (options.Runtimes.Count > 0)
            return options.Runtimes;

        if (options.CurrentOnly)
            return [GamePackageRuntimes.CurrentHost()];

        return artifact.Runtimes;
    }

    private void BuildSharedMods(IReadOnlyList<GameArtifactSpec> artifacts, bool verbose)
    {
        var built = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var artifact in artifacts)
        {
            foreach (var mod in artifact.Mods)
            {
                foreach (var project in mod.BuildProjects)
                {
                    var fullPath = GamePackagePayload.ResolveRepoPath(repositoryRoot, project);

                    if (!built.Add(fullPath))
                        continue;

                    Console.WriteLine($"Building mod project {project}...");
                    RunDotnet(BuildArgs(fullPath, verbose), $"Failed to build mod project '{project}'");
                }
            }
        }
    }

    private (string ExePath, string? ArchivePath) PublishArtifact(
        GameArtifactSpec artifact,
        string runtime,
        string distRoot,
        GamePackageOptions options)
    {
        var projectPath = GamePackagePayload.ResolveRepoPath(repositoryRoot, artifact.ProjectPath);
        var outputDir = Path.Combine(distRoot, runtime, artifact.Name);
        GamePackageFiles.ResetDirectory(outputDir);

        Console.WriteLine($"Publishing {artifact.Name} for {runtime}...");
        var args = BuildPublishArgs(projectPath, artifact, runtime, outputDir, options);

        RunDotnet(args, $"Failed to publish {artifact.Name} for {runtime}");
        var expected = GamePackagePayload.Copy(repositoryRoot, artifact, runtime, outputDir);
        var exeFileName = GamePackageRuntimes.ExecutableFileName(artifact.ExecutableName, runtime);

        if (options.Verify)
        {
            var violations = GamePackageVerifier.Verify(outputDir, exeFileName, expected);

            if (violations.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Packaging verification failed for {artifact.Name} ({runtime}):"
                    + Environment.NewLine
                    + string.Join(Environment.NewLine, violations.Select(v => $"  - {v}")));
            }
        }

        var archivePath = options.CreateArchive
            ? GamePackageArchive.Create(outputDir, Path.Combine(distRoot, "archives"), artifact.Name, runtime, exeFileName)
            : null;
        return (Path.Combine(outputDir, exeFileName), archivePath);
    }

    private static List<string> BuildArgs(string projectPath, bool verbose)
    {
        var args = new List<string> { "build", projectPath, "-c", "Release", "--nologo" };

        if (!verbose)
            args.AddRange(["--verbosity", "quiet"]);

        return args;
    }

    private void RunDotnet(IReadOnlyList<string> arguments, string failureMessage)
    {
        var startInfo = new ProcessStartInfo("dotnet") { WorkingDirectory = repositoryRoot };

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start dotnet process.");
        process.WaitForExit();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{failureMessage} (exit code {process.ExitCode}).");
    }
}
