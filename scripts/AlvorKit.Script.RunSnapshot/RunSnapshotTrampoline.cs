namespace AlvorKit;

/// <summary>Installs unchanging Win32 trampolines without overwriting active trampoline binaries.</summary>
internal static class RunSnapshotTrampoline
{
    private const string ConsoleFile = "alvor-trampoline-console.exe";
    private const string WindowsFile = "alvor-trampoline-windows.exe";
    private const string ConsoleSignature = "ALVOR_TRAMPOLINE_V1_CONSOLE";
    private const string WindowsSignature = "ALVOR_TRAMPOLINE_V1_WINDOWS";

    /// <summary>Ensures the matching unchanging trampoline exists at <paramref name="exePath"/>.</summary>
    internal static void EnsureInstalled(string exePath, string outputType, string trampolineDir)
    {
        if (string.IsNullOrWhiteSpace(trampolineDir))
            return;

        var isWindows = string.Equals(outputType, "WinExe", StringComparison.OrdinalIgnoreCase);
        var stubPath = Path.Combine(trampolineDir, isWindows ? WindowsFile : ConsoleFile);
        var signature = isWindows ? WindowsSignature : ConsoleSignature;

        if (!File.Exists(stubPath))
            throw new FileNotFoundException($"AlvorKit run-snapshot trampoline was not found at '{stubPath}'.", stubPath);

        if (File.Exists(exePath) && HasSignature(exePath, signature))
            return;

        var tempPath = $"{exePath}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";

        try
        {
            File.Copy(stubPath, tempPath, true);
            File.Move(tempPath, exePath, true);
        }
        catch (IOException)
        {
            TryDeleteFile(tempPath);
        }
        catch (UnauthorizedAccessException)
        {
            TryDeleteFile(tempPath);
        }
    }

    private static bool HasSignature(string path, string signature)
    {
        try
        {
            var info = new FileInfo(path);

            if (info.Length > 65536)
                return false;

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[info.Length];
            stream.ReadExactly(bytes);
            var marker = Encoding.ASCII.GetBytes(signature);
            return bytes.AsSpan().IndexOf(marker) >= 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
