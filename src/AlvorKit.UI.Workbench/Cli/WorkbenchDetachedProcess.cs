using System.Collections;

namespace AlvorKit;

/// <summary>Launches a detached background daemon process without inheriting the caller's stdout/stderr pipe handles.</summary>
[ExcludeFromCodeCoverage]
internal static class WorkbenchDetachedProcess
{
    private const uint DetachedProcessFlag = 0x00000008;
    private const uint CreateNewProcessGroupFlag = 0x00000200;
    private const uint CreateUnicodeEnvironmentFlag = 0x00000400;
    private const uint CreateNoWindowFlag = 0x08000000;

    /// <summary>Starts <paramref name="exePath"/> detached with <paramref name="arguments"/> and <paramref name="envOverrides"/>.</summary>
    internal static bool Start(
        string exePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string> envOverrides)
    {
        if (OperatingSystem.IsWindows())
            return StartWindowsDetached(exePath, arguments, workingDirectory, envOverrides);

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        for (var i = 0; i < arguments.Count; i++)
            psi.ArgumentList.Add(arguments[i]);

        foreach (var pair in envOverrides)
            psi.Environment[pair.Key] = pair.Value;

        using var proc = Process.Start(psi);
        return proc != null;
    }

    /// <summary>Builds a sorted double-null-terminated Unicode Windows environment block with <paramref name="overrides"/> applied.</summary>
    internal static string BuildUnicodeEnvironmentBlock(
        IDictionary baseEnvironment,
        IReadOnlyDictionary<string, string> overrides)
    {
        SortedDictionary<string, string> merged = [with(StringComparer.OrdinalIgnoreCase)];

        foreach (DictionaryEntry entry in baseEnvironment)
        {
            if (entry.Key is string key && key.Length > 0 && entry.Value is string val)
                merged[key] = val;
        }

        foreach (var pair in overrides)
            merged[pair.Key] = pair.Value;

        var sb = new StringBuilder(4096);

        foreach (var pair in merged)
            sb.Append(pair.Key).Append('=').Append(pair.Value).Append('\0');

        sb.Append('\0');
        return sb.ToString();
    }

    private static bool StartWindowsDetached(
        string exePath,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string> envOverrides)
    {
        var cmdLine = BuildCommandLine(exePath, arguments);
        var envBlock = BuildUnicodeEnvironmentBlock(Environment.GetEnvironmentVariables(), envOverrides);
        var startup = new StartupInfo { Cb = Marshal.SizeOf<StartupInfo>() };
        var flags = DetachedProcessFlag | CreateNoWindowFlag | CreateNewProcessGroupFlag | CreateUnicodeEnvironmentFlag;
        var envPtr = Marshal.StringToHGlobalUni(envBlock);

        try
        {
            var ok = CreateProcessW(
                exePath,
                cmdLine,
                0,
                0,
                false,
                flags,
                envPtr,
                workingDirectory,
                ref startup,
                out var info);

            if (!ok)
                return false;

            if (info.ProcessHandle != 0)
                CloseHandle(info.ProcessHandle);

            if (info.ThreadHandle != 0)
                CloseHandle(info.ThreadHandle);

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(envPtr);
        }
    }

    private static string BuildCommandLine(string exePath, IReadOnlyList<string> arguments)
    {
        var sb = new StringBuilder();
        AppendQuoted(sb, exePath);

        for (var i = 0; i < arguments.Count; i++)
        {
            sb.Append(' ');
            AppendQuoted(sb, arguments[i]);
        }

        return sb.ToString();
    }

    private static void AppendQuoted(StringBuilder sb, string value)
    {
        sb.Append('"');
        sb.Append(value.Replace("\"", "\\\""));
        sb.Append('"');
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Cb;
        public nint Reserved;
        public nint Desktop;
        public nint Title;
        public int X;
        public int Y;
        public int XSize;
        public int YSize;
        public int XCountChars;
        public int YCountChars;
        public int FillAttribute;
        public int Flags;
        public short ShowWindow;
        public short CbReserved2;
        public nint Reserved2;
        public nint StdInput;
        public nint StdOutput;
        public nint StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint ProcessHandle;
        public nint ThreadHandle;
        public int ProcessId;
        public int ThreadId;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcessW(
        string? applicationName,
        string commandLine,
        nint processAttributes,
        nint threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint creationFlags,
        nint environment,
        string? currentDirectory,
        ref StartupInfo startupInfo,
        out ProcessInformation processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}
