namespace AlvorKit;

/// <summary>Builds <c>patch</c> (<c>start</c>, <c>apply</c>, <c>status</c>, <c>stop</c>) and hidden <c>patch-host</c> commands.</summary>
internal static class BridgeCliPatchCommands
{
    /// <summary>Registers hot-patch subcommands on <paramref name="root"/>.</summary>
    internal static void Register(
        RootCommand root,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        var patch = new Command("patch", "Apply live Debug EnC method-body hot patches to an editable AlvorBridge session.");
        patch.Subcommands.Add(CreateStart(sessionOpt, discoveryOpt));
        patch.Subcommands.Add(CreateApply(sessionOpt, discoveryOpt));
        patch.Subcommands.Add(CreateStatus(sessionOpt, discoveryOpt));
        patch.Subcommands.Add(CreateStop(sessionOpt, discoveryOpt));
        root.Subcommands.Add(patch);
        root.Subcommands.Add(CreateHost(sessionOpt, discoveryOpt));
    }

    private static Command CreateStart(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var cmd = new Command("start", "Start the per-session Roslyn hot-patch coordinator.");
        cmd.SetAction(parse =>
        {
            var discoveryDir = parse.GetValue(discoveryOpt);
            var session = BridgeHttpClient.ResolveSession(parse.GetValue(sessionOpt), discoveryDir);
            var manifest = BridgePatchCoordinatorClient.Start(session, discoveryDir);
            BridgeCliInspectCommands.PrintValue(manifest);
            return 0;
        });
        return cmd;
    }

    private static Command CreateApply(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var fileArg = new Argument<string>("file") { Description = "Path to the edited .cs file inside the editable project." };
        var idOpt = new Option<string?>("--id") { Description = "Optional idempotency update id." };
        var cmd = new Command("apply", "Compile and apply a single-method body edit from disk directly into the running process.");
        cmd.Arguments.Add(fileArg);
        cmd.Options.Add(idOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            var discoveryDir = parse.GetValue(discoveryOpt);
            var session = BridgeHttpClient.ResolveSession(parse.GetValue(sessionOpt), discoveryDir);
            var manifest = BridgePatchCoordinatorClient.EnsureStarted(session, discoveryDir);
            var sourcePath = Path.GetFullPath(parse.GetRequiredValue(fileArg));
            var response = await BridgePatchCoordinatorClient.SendAsync(
                manifest, new("apply", sourcePath, parse.GetValue(idOpt)), ct);
            BridgeCliInspectCommands.PrintValue(response);
            return response.Ok ? 0 : 1;
        });
        return cmd;
    }

    private static Command CreateStatus(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var cmd = new Command("status", "Show target hot-patch capabilities, generation, history, and coordinator state.");
        cmd.SetAction(async (parse, ct) =>
        {
            var discoveryDir = parse.GetValue(discoveryOpt);
            var session = BridgeHttpClient.ResolveSession(parse.GetValue(sessionOpt), discoveryDir);
            using var client = new BridgeHttpClient(session);
            var capabilities = await client.GetAsync<BridgePatchCapabilities>("/api/patch", ct);
            var coordinator = BridgePatchCoordinatorClient.TryGetRunning(session.SessionId, discoveryDir);
            BridgeCliInspectCommands.PrintValue(new { capabilities, coordinator });
            return 0;
        });
        return cmd;
    }

    private static Command CreateStop(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var cmd = new Command("stop", "Stop the detached Roslyn hot-patch coordinator for a session.");
        cmd.SetAction(async (parse, ct) =>
        {
            var discoveryDir = parse.GetValue(discoveryOpt);
            var session = BridgeHttpClient.ResolveSession(parse.GetValue(sessionOpt), discoveryDir);
            var manifest = BridgePatchCoordinatorClient.TryGetRunning(session.SessionId, discoveryDir);

            if (manifest == null)
            {
                BridgeCliInspectCommands.PrintValue(new { ok = true, state = "not-running" });
                return 0;
            }

            var response = await BridgePatchCoordinatorClient.SendAsync(manifest, new("stop", null, null), ct);
            BridgeCliInspectCommands.PrintValue(response);
            return response.Ok ? 0 : 1;
        });
        return cmd;
    }

    private static Command CreateHost(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var cmd = new Command("patch-host", "Internal detached Roslyn hot-patch coordinator host.") { Hidden = true };
        cmd.SetAction(async parse =>
        {
            var sessionId = parse.GetValue(sessionOpt)
                ?? throw new InvalidOperationException("--session is required for patch-host.");
            var host = new BridgePatchCoordinatorHost(sessionId, parse.GetValue(discoveryOpt));
            return await host.RunAsync();
        });
        return cmd;
    }
}
