namespace AlvorKit;

/// <summary>Registers semantic UI tree, layout audit, and pointer-interaction commands on the AlvorBridge CLI.</summary>
internal static class BridgeCliUiCommands
{
    /// <summary>Registers <c>ui-tree</c>, <c>ui-audit</c>, <c>click-text</c>, <c>hover-text</c>, and <c>click-id</c>.</summary>
    internal static void Register(
        RootCommand root,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        root.Subcommands.Add(CreateUiTree(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateUiAudit(sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateTextInteract(
            "click-text", "Locate a visible UI control by text and click it.", "click-text", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateTextInteract(
            "hover-text", "Locate a visible UI control by text and hover it.", "hover-text", sessionOpt, discoveryOpt));
        root.Subcommands.Add(CreateClickId(sessionOpt, discoveryOpt));
    }

    /// <summary>Formats a compact human- and agent-readable summary for a <see cref="BridgeUiAuditReport"/>.</summary>
    internal static string FormatAuditReport(BridgeUiAuditReport report)
    {
        var sb = new StringBuilder();
        sb.AppendFormat(CultureInfo.InvariantCulture, "UI Audit [{0}]", report.Viewport);

        if (!string.IsNullOrEmpty(report.Story))
            sb.Append(" story=").Append(report.Story);

        sb.AppendFormat(
            CultureInfo.InvariantCulture,
            " nodes={0} errors={1} warnings={2}",
            report.NodeCount,
            report.ErrorCount,
            report.WarningCount);

        for (var i = 0; i < report.Diagnostics.Length; i++)
        {
            var diag = report.Diagnostics[i];
            sb.Append('\n').Append("  [").Append(diag.Severity).Append("] ").Append(diag.Code).Append(' ').Append(diag.Path);

            if (!string.IsNullOrEmpty(diag.UiKey))
                sb.Append(" #").Append(diag.UiKey);

            sb.AppendFormat(CultureInfo.InvariantCulture, " (ent={0})", diag.EntId);

            if (diag.Measured is { } measured)
                sb.AppendFormat(CultureInfo.InvariantCulture, " measured={0:0.#}x{1:0.#}", measured.W, measured.H);

            if (diag.Available is { } available)
                sb.AppendFormat(CultureInfo.InvariantCulture, " available={0:0.#}x{1:0.#}", available.W, available.H);
        }

        return sb.ToString();
    }

    private static Command CreateUiTree(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var visibleOnlyOpt = new Option<bool>("--visible-only") { Description = "Include only visible in-viewport nodes." };
        var cmd = new Command("ui-tree", "Print a concise indented hierarchy of live UI nodes.");
        cmd.Options.Add(scopeOpt);
        cmd.Options.Add(visibleOnlyOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var snapshot = await client.GetAsync<BridgeUiSnapshot>($"/api/scopes/{scopeId}/ui", ct);

            if (!snapshot.HasUi)
                Console.WriteLine("No active UI runtime on scope.");
            else Console.WriteLine(BridgeUiLocator.FormatTree(snapshot, parse.GetValue(visibleOnlyOpt)));

            return 0;
        });
        return cmd;
    }

    private static Command CreateUiAudit(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var failOnErrorOpt = new Option<bool>("--fail-on-error")
        {
            Description = "Exit with a non-zero status code when errorCount > 0."
        };
        var cmd = new Command("ui-audit", "Run the live UI layout, typography, glyph, and focusability audit.");
        cmd.Options.Add(scopeOpt);
        cmd.Options.Add(failOnErrorOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var report = await client.GetAsync<BridgeUiAuditReport>($"/api/scopes/{scopeId}/ui/audit", ct);
            Console.WriteLine(FormatAuditReport(report));
            return parse.GetValue(failOnErrorOpt) && report.ErrorCount > 0 ? 1 : 0;
        });
        return cmd;
    }

    private static Command CreateTextInteract(
        string name,
        string description,
        string action,
        Option<string?> sessionOpt,
        Option<string?> discoveryOpt)
    {
        var textArg = new Argument<string>("text") { Description = "Visible UI text to match." };
        var exactOpt = new Option<bool>("--exact") { Description = "Require an exact match instead of a substring match." };
        var indexOpt = new Option<int>("--index")
        {
            Description = "Zero-based index among matching visible controls.",
            DefaultValueFactory = _ => 0
        };
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var cmd = new Command(name, description);
        cmd.Arguments.Add(textArg);
        cmd.Options.Add(exactOpt);
        cmd.Options.Add(indexOpt);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var request = new BridgeUiInteractRequest(
                action,
                parse.GetRequiredValue(textArg),
                null,
                parse.GetValue(exactOpt),
                parse.GetValue(indexOpt));
            BridgeCliInspectCommands.PrintJson(await client.PostRawAsync($"/api/scopes/{scopeId}/ui/interact", request, ct));
            return 0;
        });
        return cmd;
    }

    private static Command CreateClickId(Option<string?> sessionOpt, Option<string?> discoveryOpt)
    {
        var keyArg = new Argument<string>("key") { Description = "Exact semantic UI key assigned via UiKeyFV." };
        var scopeOpt = new Option<string?>("--scope") { Description = "Scope id, label, or type name." };
        var cmd = new Command("click-id", "Locate a visible UI node by semantic key and click it.");
        cmd.Arguments.Add(keyArg);
        cmd.Options.Add(scopeOpt);
        cmd.SetAction(async (parse, ct) =>
        {
            using var client = BridgeCliInspectCommands.OpenClient(parse, sessionOpt, discoveryOpt);
            var scopeId = await client.ResolveScopeIdAsync(parse.GetValue(scopeOpt), ct);
            var request = new BridgeUiInteractRequest("click-id", null, parse.GetRequiredValue(keyArg), true, 0);
            BridgeCliInspectCommands.PrintJson(await client.PostRawAsync($"/api/scopes/{scopeId}/ui/interact", request, ct));
            return 0;
        });
        return cmd;
    }
}
