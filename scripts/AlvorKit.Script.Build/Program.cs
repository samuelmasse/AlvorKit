namespace AlvorKit;

/// <summary>Serializes overlapping <c>dotnet</c> build commands across agents and tools via a Windows named mutex.</summary>
internal static class Program
{
    private const string DefaultLockName = "Local\\AlvorBuildLock";
    private const int DefaultTimeoutSeconds = 600;

    /// <summary>Acquires the shared build mutex around <c>dotnet</c> invocations and forwards the exit code.</summary>
    public static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "-?")
        {
            PrintUsage();
            return 0;
        }

        var lockName = DefaultLockName;
        var timeoutSeconds = DefaultTimeoutSeconds;
        var index = 0;

        while (index < args.Length)
        {
            var arg = args[index];

            if (arg == "--")
            {
                index++;
                break;
            }

            if (arg == "--lock-name" && index + 1 < args.Length)
            {
                lockName = args[index + 1];
                index += 2;
                continue;
            }

            if (arg == "--timeout-seconds" && index + 1 < args.Length
                && int.TryParse(args[index + 1], CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
            {
                timeoutSeconds = parsed;
                index += 2;
                continue;
            }

            break;
        }

        var dotnetArgs = args[index..];

        if (dotnetArgs.Length == 0)
        {
            Console.Error.WriteLine("[alvor-build] Missing dotnet arguments.");
            PrintUsage();
            return 2;
        }

        return BuildLockRunner.Run(lockName, TimeSpan.FromSeconds(timeoutSeconds), dotnetArgs);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: AlvorKit.Script.Build [--lock-name <name>] [--timeout-seconds <sec>] [--] <dotnet-args...>");
        Console.WriteLine();
        Console.WriteLine("Examples:");
        Console.WriteLine("  AlvorKit.Script.Build build SoulsRE.slnx -c Release");
        Console.WriteLine("  AlvorKit.Script.Build test SoulsRE.slnx -c Release");
        Console.WriteLine("  AlvorKit.Script.Build run -c Release --project src/SoulsRE/SoulsRE.csproj -- --help");
        Console.WriteLine();
        Console.WriteLine("For 'run', the shared build mutex is held only during compilation and released before launching the app.");
    }
}
