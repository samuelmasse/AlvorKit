namespace AlvorKit;

/// <summary>Entry point for VideoInspect CLI commands.</summary>
[ExcludeFromCodeCoverage]
internal static class Program
{
    /// <summary>Runs a VideoInspect command and returns a process exit code.</summary>
    /// <param name="args">Command-line arguments supplied by the caller.</param>
    public static int Main(string[] args) => VideoInspectCli.Run(args, Console.Out);
}
