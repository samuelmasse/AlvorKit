namespace AlvorKit;

/// <summary>Reusable <c>System.CommandLine</c> entry point for game menu workbench executables.</summary>
[ExcludeFromCodeCoverage]
public static class WorkbenchCli
{
    /// <summary>Parses <paramref name="args"/> and executes the requested workbench CLI command synchronously.</summary>
    public static int Run(WorkbenchAppSpec spec, string[] args) =>
        RunAsync(spec, args).GetAwaiter().GetResult();

    /// <summary>Parses <paramref name="args"/> and executes the requested workbench CLI command asynchronously.</summary>
    public static async Task<int> RunAsync(WorkbenchAppSpec spec, string[] args)
    {
        try
        {
            var root = BuildRootCommand(spec);
            return await root.Parse(args).InvokeAsync(new() { EnableDefaultExceptionHandler = false });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    /// <summary>Constructs the complete <see cref="RootCommand"/> command tree for <paramref name="spec"/>.</summary>
    public static RootCommand BuildRootCommand(WorkbenchAppSpec spec)
    {
        var root = new RootCommand($"Menu workbench CLI for {spec.Name}.");
        root.Subcommands.Add(CreateGalleryCommand(spec));
        root.Subcommands.Add(CreateVerifyCommand(spec));
        root.Subcommands.Add(CreateReloadCommand(spec));
        root.Subcommands.Add(CreateWatchCommand(spec));
        root.Subcommands.Add(CreateCaptureFixtureCommand());
        root.Subcommands.Add(CreateDaemonCommand(spec));
        root.Subcommands.Add(CreateStatusCommand(spec));
        root.Subcommands.Add(CreateStopCommand(spec));
        return root;
    }

    private static Command CreateGalleryCommand(WorkbenchAppSpec spec)
    {
        var outOpt = new Option<string?>("--out") { Description = "Directory receiving PNGs, contact sheet, and audit JSON." };
        var viewportsOpt = new Option<string[]>("--viewports") { Description = "Viewport specs such as 1280x720@1,1920x1080@1.5." };
        var cmd = new Command("gallery", "Render, audit, and stitch all visual reference gallery stories.");
        cmd.Options.Add(outOpt);
        cmd.Options.Add(viewportsOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = await WorkbenchDaemonClient.EnsureConnectedAsync(spec, ct);
            var req = new WorkbenchGalleryRequest(parse.GetValue(viewportsOpt), parse.GetValue(outOpt));
            var result = await client.PostAsync<WorkbenchGalleryRequest, WorkbenchVerifyResult>("/api/gallery", req, ct);
            Console.WriteLine(JsonSerializer.Serialize(result, WorkbenchJson.Indented));
            return ReportVerifyOutcome(result, true, Console.Error);
        });
        return cmd;
    }

    private static Command CreateVerifyCommand(WorkbenchAppSpec spec)
    {
        var reloadOpt = new Option<string[]>("--reload") { Description = "Project paths or assembly names to hot-reload first." };
        var storiesOpt = new Option<string[]>("--stories") { Description = "Story glob patterns such as NewWorld/*,MainMenu/*." };
        var viewportsOpt = new Option<string[]>("--viewports") { Description = "Viewport specs such as 1280x720@1,1600x900@1." };
        var outOpt = new Option<string?>("--out") { Description = "Directory receiving tile PNGs, contact-sheet.png, and audit.json." };
        var failOpt = new Option<bool>("--fail-on-error") { Description = "Return exit code 1 when any tile has audit errors." };
        var cmd = new Command("verify", "Hot-reload changed menu code, render matching stories, audit, and emit contact sheet.");
        cmd.Options.Add(reloadOpt);
        cmd.Options.Add(storiesOpt);
        cmd.Options.Add(viewportsOpt);
        cmd.Options.Add(outOpt);
        cmd.Options.Add(failOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = await WorkbenchDaemonClient.EnsureConnectedAsync(spec, ct);
            var req = new WorkbenchVerifyRequest(
                parse.GetValue(storiesOpt),
                parse.GetValue(viewportsOpt),
                parse.GetValue(reloadOpt),
                parse.GetValue(outOpt),
                null,
                null);
            var result = await client.PostAsync<WorkbenchVerifyRequest, WorkbenchVerifyResult>("/api/verify", req, ct);
            Console.WriteLine(JsonSerializer.Serialize(result, WorkbenchJson.Indented));
            return ReportVerifyOutcome(result, parse.GetValue(failOpt), Console.Error);
        });
        return cmd;
    }

    private static Command CreateReloadCommand(WorkbenchAppSpec spec)
    {
        var projectsOpt = new Option<string[]>("--projects") { Description = "Optional project paths or assembly names to reload." };
        var cmd = new Command("reload", "Hot-reload changed menu and story projects in the resident daemon.");
        cmd.Options.Add(projectsOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = await WorkbenchDaemonClient.EnsureConnectedAsync(spec, ct);
            var (status, body) = await client.PostRawAsync(
                "/api/reload", new WorkbenchReloadRequest(parse.GetValue(projectsOpt)), ct);
            Console.WriteLine(body);
            return (int)status < 400 ? 0 : 1;
        });
        return cmd;
    }

    private static Command CreateWatchCommand(WorkbenchAppSpec spec)
    {
        var storyOpt = new Option<string?>("--story") { Description = "Initial story identifier to mount." };
        var viewportOpt = new Option<string?>("--viewport") { Description = "Initial viewport spec such as 1600x900@1." };
        var cmd = new Command("watch", "Open the interactive watch window with live file-save reload and F2 audit overlay.");
        cmd.Options.Add(storyOpt);
        cmd.Options.Add(viewportOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            var story = parse.GetValue(storyOpt);
            var viewport = parse.GetValue(viewportOpt);
            using var existing = await WorkbenchDaemonClient.TryConnectExistingAsync(spec, ct);

            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(story))
                    await existing.PostRawAsync("/api/mount", new WorkbenchMountRequest(story, viewport), ct);

                await existing.PostRawAsync("/api/window/show", new { }, ct);
                Console.WriteLine($"Shown resident workbench window at {existing.Manifest.Url}");
                return 0;
            }

            WorkbenchHost.Run(spec, true, story, viewport);
            return 0;
        });
        return cmd;
    }

    private static Command CreateCaptureFixtureCommand()
    {
        var outOpt = new Option<string>("--out") { Description = "Output JSON file path for the captured fixture.", Required = true };
        var sessionOpt = new Option<string?>("--session") { Description = "Optional AlvorBridge session id or application name." };
        var scopeOpt = new Option<string?>("--scope") { Description = "Optional scope id, label, or type name." };
        var cmd = new Command("capture-fixture", "Capture live UI and scope JSON state from a running AlvorBridge session.");
        cmd.Options.Add(outOpt);
        cmd.Options.Add(sessionOpt);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            var written = await WorkbenchFixtureCapture.CaptureAsync(
                parse.GetRequiredValue(outOpt),
                parse.GetValue(sessionOpt),
                parse.GetValue(scopeOpt),
                ct);
            Console.WriteLine($"Captured fixture to {written}");
            return 0;
        });
        return cmd;
    }

    private static Command CreateDaemonCommand(WorkbenchAppSpec spec)
    {
        var watchOpt = new Option<bool>("--watch") { Description = "Start the daemon with the interactive window visible." };
        var storyOpt = new Option<string?>("--story") { Description = "Initial story identifier." };
        var viewportOpt = new Option<string?>("--viewport") { Description = "Initial viewport specification." };
        var cmd = new Command("daemon", "Run the resident headless GPU workbench daemon in the foreground.");
        cmd.Options.Add(watchOpt);
        cmd.Options.Add(storyOpt);
        cmd.Options.Add(viewportOpt);
        cmd.SetAction(parse =>
        {
            WorkbenchHost.Run(spec, parse.GetValue(watchOpt), parse.GetValue(storyOpt), parse.GetValue(viewportOpt));
            return 0;
        });
        return cmd;
    }

    private static Command CreateStatusCommand(WorkbenchAppSpec spec)
    {
        var cmd = new Command("status", "Print live status of the resident workbench daemon for this project.");
        cmd.SetAction(async (_, ct) =>
        {
            using var client = await WorkbenchDaemonClient.TryConnectExistingAsync(spec, ct);

            if (client == null)
            {
                Console.WriteLine("{\"running\":false}");
                return 0;
            }

            var status = await client.GetAsync<WorkbenchStatusPayload>("/api/status", ct);
            Console.WriteLine(JsonSerializer.Serialize(status, WorkbenchJson.Indented));
            return 0;
        });
        return cmd;
    }

    private static Command CreateStopCommand(WorkbenchAppSpec spec)
    {
        var cmd = new Command("stop", "Shut down the resident workbench daemon for this project.");
        cmd.SetAction(async (_, ct) =>
        {
            using var client = await WorkbenchDaemonClient.TryConnectExistingAsync(spec, ct);

            if (client == null)
            {
                Console.WriteLine("No running workbench daemon found.");
                return 0;
            }

            await client.PostRawAsync("/api/shutdown", new { }, ct);
            Console.WriteLine($"Stopped workbench daemon ({client.Manifest.Url}).");
            return 0;
        });
        return cmd;
    }

    internal static int ReportVerifyOutcome(WorkbenchVerifyResult result, bool failOnAuditError, TextWriter errorWriter)
    {
        if (!result.Ok && !string.IsNullOrWhiteSpace(result.Error))
        {
            errorWriter.WriteLine(result.Error);
            return 1;
        }

        return failOnAuditError && (!result.Ok || result.ErrorCount > 0) ? 1 : 0;
    }
}
