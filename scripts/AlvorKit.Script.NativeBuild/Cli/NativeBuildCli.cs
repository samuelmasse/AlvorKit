namespace AlvorKit;

/// <summary>Coordinates parsed command-line requests with repository metadata and build services.</summary>
[ExcludeFromCodeCoverage]
internal class NativeBuildCli
{
    /// <summary>Runs the requested command and converts handled exceptions into exit code 1.</summary>
    public async Task<int> RunAsync(string[] args)
    {
        try
        {
            var root = CliParser.CreateRootCommand(RunParsedAsync);
            return await root.Parse(args).InvokeAsync(new() { EnableDefaultExceptionHandler = false });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static async Task<int> RunParsedAsync(CliRequest request)
    {
        if (request.Command == CliCommand.SysrootsStatus)
        {
            var dir = ResolveSysrootsDir(request.Sysroots?.Directory);
            return SysrootSyncer.PrintStatus(dir);
        }

        if (request.Command == CliCommand.SysrootsSync)
        {
            var options = request.Sysroots!;
            var dir = ResolveSysrootsDir(options.Directory);
            var repo = string.IsNullOrWhiteSpace(options.Repository) ? SysrootLayout.DefaultRepository : options.Repository.Trim();
            await new SysrootSyncer().SyncAsync(dir, repo, options.Tag, options.Target);
            return 0;
        }

        var repository = RepositoryLayout.FindFrom(AppContext.BaseDirectory);

        switch (request.Command)
        {
            case CliCommand.List:
                foreach (var library in repository.NativeBuildLibraries())
                    Console.WriteLine(library);
                return 0;

            case CliCommand.Version:
                Console.WriteLine(LibraryBuildContext.Load(repository, request.Selection!).NativeVersion);
                return 0;

            case CliCommand.Build:
                var target = request.Rid == null ? TargetRid.Current() : TargetRid.Parse(request.Rid);

                foreach (var library in SelectedLibraries(repository, request.Selection!))
                    await new NativeBuildRunner(LibraryBuildContext.Load(repository, library), target).BuildAsync();
                return 0;

            case CliCommand.Verify:
                await new NativeVerifyRunner(
                    LibraryBuildContext.Load(repository, request.Selection!),
                    TargetRid.Parse(request.Rid!)).VerifyAsync();
                return 0;

            case CliCommand.VerifyProfiler:
                await new ProfilerArtifactVerifier(new ProcessRunner()).VerifyAsync(
                    request.LibraryPath!,
                    request.Rid!,
                    repository.Root);
                return 0;

            case CliCommand.ClangdDb:
                await new ClangdDatabaseGenerator(new ProcessRunner()).GenerateAsync(repository.Root);
                return 0;

            default:
                throw new InvalidOperationException($"Unknown command '{request.Command}'.");
        }
    }

    private static string ResolveSysrootsDir(string? overrideDir) =>
        string.IsNullOrWhiteSpace(overrideDir) ? SysrootLayout.ResolveDefaultRoot() : Path.GetFullPath(overrideDir.Trim());

    private static IEnumerable<string> SelectedLibraries(RepositoryLayout repository, string selection) =>
        selection == "all" ? repository.NativeBuildLibraries() : [selection];
}
