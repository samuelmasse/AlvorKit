namespace AlvorKit;

/// <summary>Creates synthetic gamepad commands for the agent command line.</summary>
internal static class AgentWindowGamepadCommands
{
    /// <summary>Adds the <c>gamepad</c> command group to <paramref name="root"/>.</summary>
    internal static void AddTo(RootCommand root, AgentWindowCommandProtocol protocol)
    {
        var gamepad = new Command("gamepad", "Inject synthetic gamepad connection, button, and axis input.");
        gamepad.Subcommands.Add(CreateConnectCommand(protocol));
        gamepad.Subcommands.Add(CreateDisconnectCommand(protocol));
        gamepad.Subcommands.Add(CreateButtonCommand(protocol));
        gamepad.Subcommands.Add(CreateAxisCommand(protocol));
        root.Subcommands.Add(gamepad);
    }

    private static Command CreateConnectCommand(AgentWindowCommandProtocol protocol)
    {
        var slot = CreateSlotArgument();
        var style = AgentWindowCommandArguments.Enum<GamepadGlyphStyle>("style");
        style.Arity = ArgumentArity.ZeroOrOne;
        style.DefaultValueFactory = _ => GamepadGlyphStyle.Xbox;
        var name = AgentWindowCommandArguments.Words("name");
        name.Arity = ArgumentArity.ZeroOrMore;
        var command = new Command("connect", "Connect a synthetic gamepad slot.");
        command.Arguments.Add(slot);
        command.Arguments.Add(style);
        command.Arguments.Add(name);
        command.SetAction(parseResult => protocol.ConnectGamepad(
            parseResult.GetValue(slot),
            parseResult.GetValue(style),
            parseResult.GetValue(name)));
        return command;
    }

    private static Command CreateDisconnectCommand(AgentWindowCommandProtocol protocol)
    {
        var slot = CreateSlotArgument();
        var command = new Command("disconnect", "Disconnect a synthetic gamepad slot.");
        command.Arguments.Add(slot);
        command.SetAction(parseResult => protocol.DisconnectGamepad(parseResult.GetValue(slot)));
        return command;
    }

    private static Command CreateButtonCommand(AgentWindowCommandProtocol protocol)
    {
        var slot = CreateSlotArgument();
        var button = AgentWindowCommandArguments.Enum<GamepadButtons>("button");
        var action = AgentWindowCommandArguments.Enum<AgentWindowMouseCommandAction>("action");
        var command = new Command("button", "Inject a synthetic gamepad button down or up event.");
        command.Arguments.Add(slot);
        command.Arguments.Add(button);
        command.Arguments.Add(action);
        command.SetAction(parseResult => protocol.GamepadButton(
            parseResult.GetValue(slot),
            parseResult.GetValue(button),
            parseResult.GetValue(action)));
        return command;
    }

    private static Command CreateAxisCommand(AgentWindowCommandProtocol protocol)
    {
        var slot = CreateSlotArgument();
        var axis = AgentWindowCommandArguments.Enum<GamepadAxis>("axis");
        var value = AgentWindowCommandArguments.Float("value");
        var command = new Command("axis", "Inject a synthetic gamepad axis value.");
        command.Arguments.Add(slot);
        command.Arguments.Add(axis);
        command.Arguments.Add(value);
        command.SetAction(parseResult => protocol.GamepadAxis(
            parseResult.GetValue(slot),
            parseResult.GetValue(axis),
            parseResult.GetValue(value)));
        return command;
    }

    private static Argument<int> CreateSlotArgument() =>
        new("slot")
        {
            CustomParser = result =>
            {
                var token = AgentWindowCommandArgumentText.RequiredToken(result, "slot");

                if (token == null)
                    return 0;

                if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                    || (uint)value >= Gamepads.MaxSlots)
                {
                    result.AddError("slot must be an integer between 0 and 15.");
                    return 0;
                }

                return value;
            }
        };
}
