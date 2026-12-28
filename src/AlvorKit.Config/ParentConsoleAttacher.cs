namespace AlvorKit;

/// <summary>Attaches a <c>WinExe</c> process to its parent console only when CLI help or error output must be printed.</summary>
public static class ParentConsoleAttacher
{
    private const uint AttachParentProcess = 0xFFFFFFFF;

    /// <summary>Writes <paramref name="text"/> to stdout or stderr, attaching to a parent Windows console when needed.</summary>
    public static void WriteCliOutput(string text, bool isError)
    {
        var redirected = isError ? Console.IsErrorRedirected : Console.IsOutputRedirected;

        if (OperatingSystem.IsWindows() && !redirected)
            AttachConsole(AttachParentProcess);

        using var stream = isError ? Console.OpenStandardError() : Console.OpenStandardOutput();

        if (!stream.CanWrite)
            return;

        using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true);
        writer.Write(text);

        if (!text.EndsWith('\n'))
            writer.WriteLine();

        writer.Flush();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(uint dwProcessId);
}
