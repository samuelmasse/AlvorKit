namespace AlvorKit;

/// <summary>CLI entry point for creating, switching, and cleaning immutable run snapshots.</summary>
internal static class Program
{
    /// <summary>Executes the snapshot or clean subcommand.</summary>
    public static int Main(string[] args)
    {
        var root = new RootCommand("Creates and sweeps immutable Windows run snapshots for lock-free builds.");
        root.Subcommands.Add(BuildSnapshotCommand());
        root.Subcommands.Add(BuildCleanCommand());
        return root.Parse(args).Invoke();
    }

    private static Command BuildSnapshotCommand()
    {
        var modeOpt = new Option<string>("--mode") { Description = "Snapshot mode: exe or test.", Required = true };
        var outDirOpt = new Option<string>("--out-dir") { Description = "Build output directory.", Required = true };
        var configOpt = new Option<string>("--config") { Description = "Build configuration name.", Required = true };
        var asmOpt = new Option<string>("--assembly") { Description = "Assembly name without extension.", Required = true };
        var outTypeOpt = new Option<string>("--output-type") { Description = "MSBuild OutputType (Exe or WinExe)." };
        var appHostOpt = new Option<string>("--apphost") { Description = "Intermediate .NET apphost executable path." };
        var trampDirOpt = new Option<string>("--trampoline-dir") { Description = "Directory containing Win32 trampolines." };

        var command = new Command("snapshot", "Creates or reuses an immutable snapshot and sweeps old unlocked snapshots.")
        {
            modeOpt, outDirOpt, configOpt, asmOpt, outTypeOpt, appHostOpt, trampDirOpt,
        };
        command.SetAction(parseResult =>
        {
            var request = new RunSnapshotRequest(
                parseResult.GetValue(modeOpt)!,
                parseResult.GetValue(outDirOpt)!,
                parseResult.GetValue(configOpt)!,
                parseResult.GetValue(asmOpt)!,
                parseResult.GetValue(outTypeOpt) ?? string.Empty,
                parseResult.GetValue(appHostOpt) ?? string.Empty,
                parseResult.GetValue(trampDirOpt) ?? string.Empty);
            RunSnapshotCreator.Create(request);
            return 0;
        });
        return command;
    }

    private static Command BuildCleanCommand()
    {
        var outDirOpt = new Option<string>("--out-dir") { Description = "Build output directory.", Required = true };
        var configOpt = new Option<string>("--config") { Description = "Build configuration name.", Required = true };
        var asmOpt = new Option<string>("--assembly") { Description = "Assembly name without extension.", Required = true };

        var command = new Command("clean", "Removes unlocked snapshots, pointer, and trampoline for one output directory.")
        {
            outDirOpt, configOpt, asmOpt,
        };
        command.SetAction(parseResult =>
        {
            RunSnapshotCleaner.CleanAll(
                parseResult.GetValue(outDirOpt)!,
                parseResult.GetValue(configOpt)!,
                parseResult.GetValue(asmOpt)!);
            return 0;
        });
        return command;
    }
}
