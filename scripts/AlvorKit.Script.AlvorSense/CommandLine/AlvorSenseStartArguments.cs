namespace AlvorKit;

/// <summary>Splits forwarded target arguments out of AlvorSense start invocations before CLI parsing.</summary>
internal static class AlvorSenseStartArguments
{
    private const string ArgOption = "--arg";
    private const string ArgOptionPrefix = "--arg=";
    private const string Delimiter = "--";

    /// <summary>Separates AlvorSense start options from forwarded target arguments.</summary>
    /// <param name="args">Original command-line arguments.</param>
    /// <returns>The AlvorSense arguments to parse and the ordered target arguments to forward.</returns>
    internal static (string[] ScriptArgs, string[] TargetArgs) Split(string[] args)
    {
        if (args.Length == 0 || !args[0].Equals("start", StringComparison.OrdinalIgnoreCase))
            return (args, []);

        var scriptArgs = new List<string>(args.Length) { args[0] };
        var targetArgs = new List<string>();

        for (var i = 1; i < args.Length; i++)
        {
            var token = args[i];

            if (token == Delimiter)
            {
                for (var j = i + 1; j < args.Length; j++)
                    targetArgs.Add(args[j]);

                break;
            }

            if (token == ArgOption)
            {
                targetArgs.Add(AlvorSenseCliOptions.OptionValue(args, ref i, ArgOption));
                continue;
            }

            if (token.StartsWith(ArgOptionPrefix, StringComparison.Ordinal))
            {
                targetArgs.Add(token[ArgOptionPrefix.Length..]);
                continue;
            }

            scriptArgs.Add(token);

            if (TakesValue(token) && i + 1 < args.Length)
                scriptArgs.Add(args[++i]);
        }

        return ([.. scriptArgs], [.. targetArgs]);
    }

    private static bool TakesValue(string option) =>
        option is "--id" or "--project" or "--assembly" or "--editable-project" or "--workdir" or "--env" or "--timeout";
}
