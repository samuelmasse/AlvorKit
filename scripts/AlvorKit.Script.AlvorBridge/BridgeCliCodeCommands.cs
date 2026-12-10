namespace AlvorKit;

/// <summary>Builds live mutation (<c>mutate</c>, <c>delete-ent</c>) and scoped C# <c>eval</c> commands for the AlvorBridge CLI.</summary>
internal static class BridgeCliCodeCommands
{
    /// <summary>Registers live mutation and C# eval subcommands on <paramref name="root"/>.</summary>
    internal static void Register(
        RootCommand root,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        root.Subcommands.Add(CreateMutate(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateDeleteEnt(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateSnapshot(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateDiff(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateEval(sessionOpt, discoveryOpt));
    }

    private static Command CreateMutate(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var entArg = new Argument<string>("ent-id") { Description = "Opaque Ent id (for example ent-1)." };
        var compArg = new Argument<string>("component") { Description = "Component display or full name." };
        var valueOpt = new Option<string?>("--value") { Description = "JSON literal value to assign (e.g. 100, true, [1,2,3], \"text\")." };
        var unsetOpt = new Option<bool>("--unset") { Description = "Unset a sparse component instead of writing a value." };
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };

        var cmd = new Command("mutate", "Set or unset one component on a live Ent.");
        cmd.Arguments.Add(entArg);
        cmd.Arguments.Add(compArg);
        cmd.Options.Add(valueOpt);
        cmd.Options.Add(unsetOpt);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            var unset = parse.GetValue(unsetOpt);
            var rawValue = parse.GetValue(valueOpt);

            if (!unset && rawValue == null)
                throw new InvalidOperationException("Pass either --value <json> or --unset.");

            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var entId = Uri.EscapeDataString(parse.GetRequiredValue(entArg));
            var comp = Uri.EscapeDataString(parse.GetRequiredValue(compArg));
            var body = unset ? "{\"unset\":true}" : $"{{\"value\":{rawValue}}}";
            BridgeCliInspectCommands.PrintJson(
                await client.PostRawAsync($"/api/scopes/{scopeId}/ents/{entId}/components/{comp}", body, ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateDeleteEnt(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var entArg = new Argument<string>("ent-id") { Description = "Opaque Ent id to dispose." };
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var cmd = new Command("delete-ent", "Dispose a live Ent in its arena.");
        cmd.Arguments.Add(entArg);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var entId = Uri.EscapeDataString(parse.GetRequiredValue(entArg));
            BridgeCliInspectCommands.PrintJson(await client.DeleteRawAsync($"/api/scopes/{scopeId}/ents/{entId}", ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateEval(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Target scope id, label, or type name." };
        var fileOpt = new Option<string?>("--file") { Description = "C# file implementing IBridgeEvalCommand (or snippet)." };
        var codeOpt = new Option<string?>("--code") { Description = "Inline C# snippet body with 'output' in scope." };
        var injectOpt = new Option<string?>("--inject") { Description = "DI parameters for --code snippets (e.g. 'WorldEnts ents')." };
        var frozenOpt = new Option<bool>("--frozen") { Description = "Run on the frozen-heartbeat thread when stalled." };

        var cmd = new Command("eval", "Compile and run a disposable scoped C# command inside a live Bridge process.");
        cmd.Options.Add(scopeOpt);
        cmd.Options.Add(fileOpt);
        cmd.Options.Add(codeOpt);
        cmd.Options.Add(injectOpt);
        cmd.Options.Add(frozenOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            var file = parse.GetValue(fileOpt);
            var code = parse.GetValue(codeOpt);
            var inject = parse.GetValue(injectOpt);
            var frozen = parse.GetValue(frozenOpt);

            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var (scopeId, attributeType) = await client.ResolveScopeAsync(parse.GetValue(scopeOpt), ct);
            var source = ResolveEvalSource(file, code, inject, attributeType);
            var manifest = await client.GetAsync<BridgeReferenceManifest>("/api/references", ct);
            var compiled = BridgeEvalCompiler.Compile(source, manifest);
            var request = new BridgeEvalRequest(compiled.EntryType, compiled.Assembly, compiled.Symbols, frozen);
            var result = await client.PostAsync<BridgeEvalResult>($"/api/scopes/{scopeId}/eval", request, ct);
            BridgeCliInspectCommands.PrintValue(result);
            return result.Status == "Completed" ? 0 : 1;
        });
        return cmd;
    }

    private static string ResolveEvalSource(string? file, string? code, string? inject, string? scopeAttributeType)
    {
        if (!string.IsNullOrWhiteSpace(file) && !string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("Specify either --file or --code, not both.");

        if (!string.IsNullOrWhiteSpace(code))
            return BridgeEvalCompiler.WrapSnippet(code, inject, scopeAttributeType);

        string raw;

        if (!string.IsNullOrWhiteSpace(file))
        {
            var fullPath = Path.GetFullPath(file);

            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Eval source file was not found.", fullPath);

            raw = File.ReadAllText(fullPath, Encoding.UTF8);
        }
        else if (Console.IsInputRedirected)
        {
            raw = Console.In.ReadToEnd();
        }
        else
        {
            throw new InvalidOperationException("Provide --code <snippet>, --file <path>, or pipe C# source on stdin.");
        }

        return !string.IsNullOrWhiteSpace(inject) ? BridgeEvalCompiler.WrapSnippet(raw, inject, scopeAttributeType) : raw;
    }

    private static Command CreateSnapshot(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var entOpt = new Option<string?>("--ent") { Description = "Optional single Ent id to snapshot." };
        var cmd = new Command("snapshot", "Capture a baseline ECS snapshot for diffing.");
        cmd.Options.Add(scopeOpt);
        cmd.Options.Add(entOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var entId = parse.GetValue(entOpt);
            BridgeCliInspectCommands.PrintJson(
                await client.PostRawAsync($"/api/scopes/{scopeId}/snapshots", entId != null ? new { entId } : new { }, ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateDiff(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var snapOpt = new Option<string?>("--snapshot") { Description = "Optional baseline snapshot id." };
        var cmd = new Command("diff", "Diff live scope ECS state against a baseline snapshot.");
        cmd.Options.Add(scopeOpt);
        cmd.Options.Add(snapOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var snapshotId = parse.GetValue(snapOpt);
            BridgeCliInspectCommands.PrintJson(
                await client.PostRawAsync($"/api/scopes/{scopeId}/diff", snapshotId != null ? new { snapshotId } : new { }, ct));
            return 0;
        });
        return cmd;
    }
}
