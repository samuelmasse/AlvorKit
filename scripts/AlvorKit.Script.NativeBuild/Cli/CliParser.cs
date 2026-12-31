namespace AlvorKit;

/// <summary>Pure parser for the native build command-line arguments.</summary>
internal static class CliParser
{
    /// <summary>Parses arguments into a request or throws a user-facing argument error.</summary>
    public static CliRequest Parse(IReadOnlyList<string> args)
    {
        CliRequest? request = null;
        var result = CreateRootCommand(parsed =>
        {
            request = parsed;
            return Task.FromResult(0);
        }).Parse(args.ToArray());
        ThrowIfErrors(result);
        var exitCode = result.InvokeAsync(SilentInvocation()).GetAwaiter().GetResult();

        if (exitCode != 0)
            throw new ArgumentException($"Command exited with code {exitCode}.");

        return request ?? throw new ArgumentException("A native build command is required.");
    }

    /// <summary>Creates the command tree for the native build runner.</summary>
    /// <param name="execute">Action that executes the parsed request.</param>
    internal static RootCommand CreateRootCommand(Func<CliRequest, Task<int>> execute)
    {
        var root = new RootCommand("AlvorKit native build runner.");
        root.Subcommands.Add(CreateListCommand(execute));
        root.Subcommands.Add(CreateVersionCommand(execute));
        root.Subcommands.Add(CreateBuildCommand(execute));
        root.Subcommands.Add(CreateVerifyCommand(execute));
        root.Subcommands.Add(CreateVerifyProfilerCommand(execute));
        root.Subcommands.Add(CreateClangdDbCommand(execute));
        root.Subcommands.Add(CreateSysrootsCommand(execute));
        return root;
    }

    private static Command CreateListCommand(Func<CliRequest, Task<int>> execute)
    {
        var command = new Command("list", "List libraries with native build manifests.");
        command.SetAction(_ => execute(new(CliCommand.List, null, null, null, null)));
        return command;
    }

    private static Command CreateVersionCommand(Func<CliRequest, Task<int>> execute)
    {
        var library = new Argument<string>("library") { Description = "Native library name." };
        var command = new Command("version", "Print one native package version.");
        command.Arguments.Add(library);
        command.SetAction(parse => execute(new(CliCommand.Version, parse.GetRequiredValue(library), null, null, null)));
        return command;
    }

    private static Command CreateBuildCommand(Func<CliRequest, Task<int>> execute)
    {
        var selection = new Argument<string>("library") { Description = "Native library name, or all." };
        var rid = new Option<string>("--rid") { Description = "Runtime identifier to build." };
        var command = new Command("build", "Build native runtime binaries.");
        command.Arguments.Add(selection);
        command.Options.Add(rid);
        command.SetAction(parse => execute(new(
            CliCommand.Build,
            parse.GetRequiredValue(selection),
            parse.GetValue(rid),
            null,
            null)));
        return command;
    }

    private static Command CreateVerifyCommand(Func<CliRequest, Task<int>> execute)
    {
        var library = new Argument<string>("library") { Description = "Native library name." };
        var rid = new Option<string>("--rid") { Description = "Runtime identifier to verify.", Required = true };
        var command = new Command("verify", "Verify one native runtime binary.");
        command.Arguments.Add(library);
        command.Options.Add(rid);
        command.SetAction(parse => execute(new(
            CliCommand.Verify,
            parse.GetRequiredValue(library),
            parse.GetRequiredValue(rid),
            null,
            null)));
        return command;
    }

    private static Command CreateVerifyProfilerCommand(Func<CliRequest, Task<int>> execute)
    {
        var libraryPath = new Option<string>("--library") { Description = "Path to the built profiler library.", Required = true };
        var rid = new Option<string>("--rid") { Description = "Target runtime identifier.", Required = true };
        var command = new Command("verify-profiler", "Verify exports, dependencies, architecture, and ABI of the profiler artifact.");
        command.Options.Add(libraryPath);
        command.Options.Add(rid);
        command.SetAction(parse => execute(new(
            CliCommand.VerifyProfiler,
            null,
            parse.GetRequiredValue(rid),
            parse.GetRequiredValue(libraryPath),
            null)));
        return command;
    }

    private static Command CreateClangdDbCommand(Func<CliRequest, Task<int>> execute)
    {
        var command = new Command("clangd-db", "Generate out/clangd/compile_commands.json for native C and C++ sources.");
        command.SetAction(_ => execute(new(CliCommand.ClangdDb, null, null, null, null)));
        return command;
    }

    private static Command CreateSysrootsCommand(Func<CliRequest, Task<int>> execute)
    {
        var root = new Command("sysroots", "Inspect or synchronize shared LLVM cross-compilation sysroots.");

        var statusDir = new Option<string>("--dir") { Description = "Override LLVM_SYSROOTS_DIR." };
        var status = new Command("status", "Show installed sysroots under LLVM_SYSROOTS_DIR.");
        status.Options.Add(statusDir);
        status.SetAction(parse => execute(new(
            CliCommand.SysrootsStatus,
            null,
            null,
            null,
            new(parse.GetValue(statusDir), null, null, null))));

        var syncDir = new Option<string>("--dir") { Description = "Override LLVM_SYSROOTS_DIR." };
        var syncRepo = new Option<string>("--repo") { Description = "GitHub repository hosting sysroot releases." };
        var syncTag = new Option<string>("--tag") { Description = "Release tag to download (defaults to latest)." };
        var syncTarget = new Option<string>("--target") { Description = "Target subset: all, win-x64, linux-x64, or macos." };
        var sync = new Command("sync", "Download, verify, and unpack cross-compilation sysroots from a GitHub Release.");
        sync.Options.Add(syncDir);
        sync.Options.Add(syncRepo);
        sync.Options.Add(syncTag);
        sync.Options.Add(syncTarget);
        sync.SetAction(parse => execute(new(
            CliCommand.SysrootsSync,
            null,
            null,
            null,
            new(parse.GetValue(syncDir), parse.GetValue(syncRepo), parse.GetValue(syncTag), parse.GetValue(syncTarget)))));

        root.Subcommands.Add(status);
        root.Subcommands.Add(sync);
        return root;
    }

    private static InvocationConfiguration SilentInvocation() =>
        new() { Output = TextWriter.Null, Error = TextWriter.Null, EnableDefaultExceptionHandler = false };

    private static void ThrowIfErrors(ParseResult result)
    {
        if (result.Action is System.CommandLine.Help.HelpAction)
            throw new ArgumentException("Help is generated by the command-line app.");

        if (result.Errors.Count > 0)
            throw new ArgumentException(string.Join(" ", result.Errors.Select(error => error.Message)));
    }
}
