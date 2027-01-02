namespace AlvorKit;

/// <summary>Entry point for the unified AlvorBridge CLI covering inspection, mutation, scoped C# eval, and Debug hot patching.</summary>
[ExcludeFromCodeCoverage]
internal static class Program
{
    /// <summary>Parses arguments and runs the requested AlvorBridge CLI operation.</summary>
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var root = BuildRootCommand();
            return await root.Parse(args).InvokeAsync(new() { EnableDefaultExceptionHandler = false });
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>Builds the complete <see cref="RootCommand"/> tree for AlvorBridge CLI execution and testing.</summary>
    internal static RootCommand BuildRootCommand()
    {
        var sessionOpt = new Option<string?>("--session")
        {
            Description = "Exact Bridge session id or application name (auto-selected if only one is running).",
            Recursive = true
        };
        var discoveryOpt = new Option<string?>("--discovery-dir")
        {
            Description = "Override per-user AlvorBridge discovery manifest directory.",
            Recursive = true
        };

        var root = new RootCommand(
            "Inspect, mutate, evaluate scoped C#, and hot-patch live AlvorBridge development sessions.");
        root.Options.Add(sessionOpt);
        root.Options.Add(discoveryOpt);

        BridgeCliInspectCommands.Register(root, sessionOpt, discoveryOpt);
        BridgeCliUiCommands.Register(root, sessionOpt, discoveryOpt);
        BridgeCliCodeCommands.Register(root, sessionOpt, discoveryOpt);
        BridgeCliPatchCommands.Register(root, sessionOpt, discoveryOpt);
        return root;
    }
}
