namespace AlvorKit;

/// <summary>Holds command-line parse inputs and the command selected by invocation.</summary>
/// <param name="args">Command-line arguments for AlvorSense parsing.</param>
/// <param name="targetArgs">Target arguments extracted for start commands.</param>
/// <param name="input">Standard input used by send commands when no explicit source is supplied.</param>
/// <param name="currentDirectory">Current directory used for command defaults.</param>
internal class AlvorSenseParseContext(
    string[] args,
    string[] targetArgs,
    TextReader input,
    string currentDirectory)
{
    private AlvorSenseCommand? command;

    /// <summary>Gets the command-line arguments being parsed by AlvorSense.</summary>
    internal string[] Args => args;

    /// <summary>Gets target arguments forwarded by a start command.</summary>
    internal string[] TargetArgs => targetArgs;

    /// <summary>Gets the standard input stream available to send commands.</summary>
    internal TextReader Input => input;

    /// <summary>Gets the current directory captured at parse time.</summary>
    internal string CurrentDirectory => currentDirectory;

    /// <summary>Gets or sets the command selected by the invoked command-line action.</summary>
    internal AlvorSenseCommand? Command { get => command; set => command = value; }

    /// <summary>Returns the selected command or fails if no command action ran.</summary>
    /// <returns>The parsed AlvorSense command.</returns>
    internal AlvorSenseCommand TakeCommand() =>
        command ?? throw new ArgumentException("A command is required.");
}
