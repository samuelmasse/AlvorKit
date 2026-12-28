namespace AlvorKit;

/// <summary>Executes <c>dotnet</c> commands under a shared cross-process lock so concurrent builds queue cleanly.</summary>
internal static class BuildLockRunner
{
    /// <summary>Runs <paramref name="dotnetArgs"/> under <paramref name="lockName"/>, releasing early for <c>run</c>.</summary>
    internal static int Run(string lockName, TimeSpan timeout, string[] dotnetArgs)
    {
        if (ShouldSplitRunBuild(dotnetArgs, out var buildArgs, out var noBuildRunArgs))
        {
            var buildExit = RunUnderLock(lockName, timeout, buildArgs);

            if (buildExit != 0)
                return buildExit;

            return RunDotnet(noBuildRunArgs);
        }

        return RunUnderLock(lockName, timeout, dotnetArgs);
    }

    private static int RunUnderLock(string lockName, TimeSpan timeout, string[] dotnetArgs) =>
        OperatingSystem.IsWindows()
            ? RunUnderWindowsMutex(lockName, timeout, dotnetArgs)
            : RunUnderPosixFileLock(lockName, timeout, dotnetArgs);

    private static int RunUnderWindowsMutex(string lockName, TimeSpan timeout, string[] dotnetArgs)
    {
        using var mutex = new Mutex(false, lockName);
        var acquired = false;

        try
        {
            acquired = AcquireMutex(mutex, lockName, timeout);

            if (!acquired)
            {
                Console.Error.WriteLine($"[alvor-build] Timed out after {timeout.TotalSeconds:0}s waiting for '{lockName}'.");
                return 1;
            }

            return RunDotnet(dotnetArgs);
        }
        finally
        {
            if (acquired)
                mutex.ReleaseMutex();
        }
    }

    private static int RunUnderPosixFileLock(string lockName, TimeSpan timeout, string[] dotnetArgs)
    {
        var safeName = SanitizeLockFileName(lockName);
        var lockPath = Path.Combine(Path.GetTempPath(), $"alvor-build-{safeName}.lock");
        var deadline = Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency);
        var loggedWait = false;
        FileStream? lockStream = null;

        try
        {
            while (lockStream == null)
            {
                try
                {
                    lockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException)
                {
                    if (Stopwatch.GetTimestamp() >= deadline)
                    {
                        Console.Error.WriteLine($"[alvor-build] Timed out after {timeout.TotalSeconds:0}s waiting for '{lockPath}'.");
                        return 1;
                    }

                    if (!loggedWait)
                    {
                        Console.Error.WriteLine($"[alvor-build] Waiting for active build ({lockPath})...");
                        loggedWait = true;
                    }

                    Thread.Sleep(150);
                }
            }

            return RunDotnet(dotnetArgs);
        }
        finally
        {
            lockStream?.Dispose();
        }
    }

    private static string SanitizeLockFileName(string lockName)
    {
        var sb = new StringBuilder(lockName.Length);

        foreach (var ch in lockName)
            sb.Append(char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '_');

        return sb.Length > 0 ? sb.ToString() : "default";
    }

    private static bool AcquireMutex(Mutex mutex, string lockName, TimeSpan timeout)
    {
        try
        {
            if (mutex.WaitOne(0))
                return true;
        }
        catch (AbandonedMutexException)
        {
            return true;
        }

        Console.Error.WriteLine($"[alvor-build] Waiting for active build ({lockName})...");

        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private static bool ShouldSplitRunBuild(
        string[] dotnetArgs,
        out string[] buildArgs,
        out string[] noBuildRunArgs)
    {
        buildArgs = [];
        noBuildRunArgs = [];

        if (dotnetArgs.Length == 0 || !string.Equals(dotnetArgs[0], "run", StringComparison.OrdinalIgnoreCase))
            return false;

        var dashDash = dotnetArgs.AsSpan().IndexOf("--");
        var runHead = dashDash >= 0 ? dotnetArgs[1..dashDash] : dotnetArgs[1..];
        var appTail = dashDash >= 0 ? dotnetArgs[dashDash..] : [];

        if (runHead.Any(a => string.Equals(a, "--no-build", StringComparison.OrdinalIgnoreCase)))
            return false;

        string? projectPath = null;
        var buildFlags = new List<string> { "build" };

        for (var i = 0; i < runHead.Length; i++)
        {
            var arg = runHead[i];

            if ((arg is "--project" or "-p") && i + 1 < runHead.Length)
            {
                projectPath = runHead[i + 1];
                i++;
                continue;
            }

            if ((arg is "-c" or "--configuration" or "-f" or "--framework" or "-r" or "--runtime" or "-v" or "--verbosity")
                && i + 1 < runHead.Length)
            {
                buildFlags.Add(arg);
                buildFlags.Add(runHead[i + 1]);
                i++;
                continue;
            }

            if (arg.StartsWith("-p:", StringComparison.Ordinal)
                || arg.StartsWith("/p:", StringComparison.Ordinal)
                || arg is "--no-restore")
            {
                buildFlags.Add(arg);
            }
        }

        if (projectPath != null)
            buildFlags.Insert(1, projectPath);

        buildArgs = [.. buildFlags];

        var runList = new List<string> { "run", "--no-build" };
        runList.AddRange(runHead);
        runList.AddRange(appTail);
        noBuildRunArgs = [.. runList];
        return true;
    }

    private static int RunDotnet(string[] args)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
        };

        foreach (var arg in args)
            startInfo.ArgumentList.Add(arg);

        using var process = Process.Start(startInfo);

        if (process == null)
        {
            Console.Error.WriteLine("[alvor-build] Failed to start dotnet.");
            return 1;
        }

        process.WaitForExit();
        return process.ExitCode;
    }
}
