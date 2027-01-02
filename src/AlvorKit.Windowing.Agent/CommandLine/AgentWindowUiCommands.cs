namespace AlvorKit;

/// <summary>Creates UI-aware inspection, interaction, and audit commands for the agent window protocol.</summary>
internal static class AgentWindowUiCommands
{
    /// <summary>Adds UI-aware commands to the root agent command.</summary>
    /// <param name="root">Root command that receives the subcommands.</param>
    /// <param name="protocol">Command protocol that receives parsed UI actions.</param>
    internal static void AddTo(RootCommand root, AgentWindowCommandProtocol protocol)
    {
        root.Subcommands.Add(CreateUiTreeCommand(protocol));
        root.Subcommands.Add(CreateClickTextCommand(protocol));
        root.Subcommands.Add(CreateHoverTextCommand(protocol));
        root.Subcommands.Add(CreateClickIdCommand(protocol));
        root.Subcommands.Add(CreateUiAuditCommand(protocol));
    }

    private static Command CreateUiTreeCommand(AgentWindowCommandProtocol protocol)
    {
        var visibleOnly = new Option<bool>("--visible-only")
        {
            Description = "Include only visible UI nodes."
        };
        var command = new Command("ui-tree", "Print the indented UI tree from the registered UI locator.");
        command.Options.Add(visibleOnly);
        command.SetAction(parseResult => protocol.UiTree(parseResult.GetValue(visibleOnly)));
        return command;
    }

    private static Command CreateClickTextCommand(AgentWindowCommandProtocol protocol)
    {
        var text = AgentWindowCommandArguments.Words("text");
        var exact = new Option<bool>("--exact") { Description = "Require an exact label match." };
        var index = CreateMatchIndexOption();
        var command = new Command("click-text", "Locate a UI element by text and perform a one-frame left click.");
        command.Arguments.Add(text);
        command.Options.Add(exact);
        command.Options.Add(index);
        command.SetAction(parseResult => protocol.ClickText(
            parseResult.GetValue(text),
            parseResult.GetValue(exact),
            parseResult.GetValue(index)));
        return command;
    }

    private static Command CreateHoverTextCommand(AgentWindowCommandProtocol protocol)
    {
        var text = AgentWindowCommandArguments.Words("text");
        var exact = new Option<bool>("--exact") { Description = "Require an exact label match." };
        var index = CreateMatchIndexOption();
        var command = new Command("hover-text", "Locate a UI element by text, move pointer, and step two hover frames.");
        command.Arguments.Add(text);
        command.Options.Add(exact);
        command.Options.Add(index);
        command.SetAction(parseResult => protocol.HoverText(
            parseResult.GetValue(text),
            parseResult.GetValue(exact),
            parseResult.GetValue(index)));
        return command;
    }

    private static Command CreateClickIdCommand(AgentWindowCommandProtocol protocol)
    {
        var key = new Argument<string>("key") { Description = "Stable UI key identifying the target element." };
        var command = new Command("click-id", "Locate a UI element by stable UI key and perform a one-frame left click.");
        command.Arguments.Add(key);
        command.SetAction(parseResult => protocol.ClickId(parseResult.GetValue(key) ?? string.Empty));
        return command;
    }

    private static Command CreateUiAuditCommand(AgentWindowCommandProtocol protocol)
    {
        var failOnError = new Option<bool>("--fail-on-error")
        {
            Description = "Report a recoverable command error when the UI audit reports errors."
        };
        var command = new Command("ui-audit", "Run a UI layout audit and print the compact report.");
        command.Options.Add(failOnError);
        command.SetAction(parseResult => protocol.UiAudit(parseResult.GetValue(failOnError)));
        return command;
    }

    private static Option<int> CreateMatchIndexOption() =>
        new("--index")
        {
            Description = "Zero-based match index when multiple UI elements match.",
            DefaultValueFactory = static _ => 0
        };
}
