namespace AlvorKit;

/// <summary>Builds inspection, clock, action, GPU, perf, section, snapshot, and diff commands for the AlvorBridge CLI.</summary>
internal static class BridgeCliInspectCommands
{
    /// <summary>Registers all inspection and runtime-control subcommands on <paramref name="root"/>.</summary>
    internal static void Register(
        RootCommand root,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        root.Subcommands.Add(CreateSessions(discoveryOpt));
        root.Subcommands.Add(CreateSimpleGet("session", "Show active session summary.", "/api/session", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateScopes(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateScopeGet("services", "List services owned by a scope.", "services", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateEnts(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateEntDetail(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateClock(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateLogs(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateSimpleGet("actions", "List registered dev actions.", "/api/actions", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateRunAction(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateScopeGet("gpu", "Inspect live GPU layers on a scope.", "gpu", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateSimpleGet("perf", "Read rolling frame timing and GC telemetry.", "/api/perf", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateScopeGet("sections", "List custom runtime sections on a scope.", "sections", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateSectionDetail(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateSimpleGet(
            "heartbeat", "Read frame heartbeat and frozen-inspection state.", "/api/heartbeat", sessionOpt, discoveryOpt));
    }

    /// <summary>Formats a JSON string with readable indentation and writes it to stdout.</summary>
    internal static void PrintJson(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        Console.WriteLine(JsonSerializer.Serialize(doc.RootElement, BridgeCliJson.Pretty));
    }

    /// <summary>Serializes <paramref name="value"/> as indented JSON and writes it to stdout.</summary>
    internal static void PrintValue<T>(T value) =>
        Console.WriteLine(JsonSerializer.Serialize(value, BridgeCliJson.Pretty));

    private static Command CreateSessions(Option<string?> discoveryOpt)
    {
        var cmd = new Command("sessions", "List running loopback AlvorBridge sessions.");
        cmd.SetAction(parse =>
        {
            var dir = parse.GetValue(discoveryOpt);
            var discovery = string.IsNullOrWhiteSpace(dir) ? new BridgeDiscovery() : new BridgeDiscovery(Path.GetFullPath(dir));
            var list = discovery.List().Select(static s => new
            {
                s.SessionId, s.Name, s.ProcessId, s.Port, s.Url, s.StartedUtc, s.AlvorSenseSessionId
            });
            PrintValue(list);
            return 0;
        });
        return cmd;
    }

    private static Command CreateSimpleGet(
        string name,
        string desc,
        string path,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        var cmd = new Command(name, desc);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            PrintJson(await client.GetRawAsync(path, ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateScopes(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var endedOpt = new Option<bool>("--ended") { Description = "Include recently ended scopes." };
        var cmd = new Command("scopes", "Show the live injector scope tree.");
        cmd.Options.Add(endedOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var path = parse.GetValue(endedOpt) ? "/api/scopes?ended=true" : "/api/scopes";
            PrintJson(await client.GetRawAsync(path, ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateScopeGet(
        string name,
        string desc,
        string suffix,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var cmd = new Command(name, desc);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            PrintJson(await client.GetRawAsync($"/api/scopes/{scopeId}/{suffix}", ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateEnts(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var qOpt = new Option<string?>("--query") { Description = "Search filter across labels, kinds, and components." };
        var hasOpt = new Option<string?>("--has") { Description = "Filter to Ents with a component name." };
        var limitOpt = new Option<int>("--limit") { Description = "Maximum Ents returned.", DefaultValueFactory = _ => 100 };
        var cmd = new Command("ents", "List live Ents in a scope.");
        cmd.Options.Add(scopeOpt);
        cmd.Options.Add(qOpt);
        cmd.Options.Add(hasOpt);
        cmd.Options.Add(limitOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var qs = new List<string> { $"limit={parse.GetValue(limitOpt)}" };

            if (parse.GetValue(qOpt) is { Length: > 0 } q) qs.Add("q=" + Uri.EscapeDataString(q));
            if (parse.GetValue(hasOpt) is { Length: > 0 } h) qs.Add("has=" + Uri.EscapeDataString(h));

            PrintJson(await client.GetRawAsync($"/api/scopes/{scopeId}/ents?{string.Join('&', qs)}", ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateEntDetail(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var entArg = new Argument<string>("ent-id") { Description = "Opaque Ent id (for example ent-1)." };
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var cmd = new Command("ent", "Inspect all components on one live Ent.");
        cmd.Arguments.Add(entArg);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var entId = Uri.EscapeDataString(parse.GetRequiredValue(entArg));
            PrintJson(await client.GetRawAsync($"/api/scopes/{scopeId}/ents/{entId}", ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateClock(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var pauseOpt = new Option<bool?>("--paused") { Description = "Pause (true) or resume (false) simulation." };
        var scaleOpt = new Option<float?>("--scale") { Description = "Simulation time scale multiplier." };
        var stepOpt = new Option<int?>("--step") { Description = "Advance simulation by N fixed ticks." };
        var cmd = new Command("clock", "Read or control the simulation clock.");
        cmd.Options.Add(pauseOpt);
        cmd.Options.Add(scaleOpt);
        cmd.Options.Add(stepOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var paused = parse.GetValue(pauseOpt);
            var scale = parse.GetValue(scaleOpt);
            var step = parse.GetValue(stepOpt);

            if (paused == null && scale == null && step == null)
                PrintJson(await client.GetRawAsync("/api/clock", ct));
            else
                PrintJson(await client.PostRawAsync("/api/clock", new { paused, timeScale = scale, stepTicks = step }, ct));

            return 0;
        });
        return cmd;
    }

    private static Command CreateLogs(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var levelOpt = new Option<string?>("--level") { Description = "Minimum level (Error, Warn, Info, Debug)." };
        var qOpt = new Option<string?>("--query") { Description = "Substring filter." };
        var limitOpt = new Option<int>("--limit") { Description = "Maximum log entries.", DefaultValueFactory = _ => 100 };
        var cmd = new Command("logs", "Query recent runtime log entries.");
        cmd.Options.Add(levelOpt);
        cmd.Options.Add(qOpt);
        cmd.Options.Add(limitOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var qs = new List<string> { $"limit={parse.GetValue(limitOpt)}" };

            if (parse.GetValue(levelOpt) is { Length: > 0 } lvl) qs.Add("level=" + Uri.EscapeDataString(lvl));
            if (parse.GetValue(qOpt) is { Length: > 0 } q) qs.Add("q=" + Uri.EscapeDataString(q));

            PrintJson(await client.GetRawAsync("/api/logs?" + string.Join('&', qs), ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateRunAction(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var nameArg = new Argument<string>("name") { Description = "Registered dev action name." };
        var argsOpt = new Option<string>("--args") { Description = "JSON object arguments.", DefaultValueFactory = _ => "{}" };
        var cmd = new Command("action", "Invoke one registered dev action.");
        cmd.Arguments.Add(nameArg);
        cmd.Options.Add(argsOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var name = Uri.EscapeDataString(parse.GetRequiredValue(nameArg));
            PrintJson(await client.PostRawAsync($"/api/actions/{name}", parse.GetValue(argsOpt) ?? "{}", ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateSectionDetail(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var nameArg = new Argument<string>("name") { Description = "Custom section name." };
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var cmd = new Command("section", "Inspect one custom runtime section.");
        cmd.Arguments.Add(nameArg);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var name = Uri.EscapeDataString(parse.GetRequiredValue(nameArg));
            PrintJson(await client.GetRawAsync($"/api/scopes/{scopeId}/sections/{name}", ct));
            return 0;
        });
        return cmd;
    }

    /// <summary>Resolves the active session from global CLI options and creates a connected HTTP client.</summary>
    internal static BridgeHttpClient OpenClient(
        ParseResult parse,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt) =>
        new(BridgeHttpClient.ResolveSession(parse.GetValue(sessionOpt), parse.GetValue(discoveryOpt)));
}
