namespace AlvorKit;

/// <summary>Builds scrubbed OS-baseline process environments that simulate launching a packaged executable directly.</summary>
internal static class GamePackageEnvironment
{
    private static readonly HashSet<string> WindowsAllowed =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "ALLUSERSPROFILE",
        "APPDATA",
        "CommonProgramFiles",
        "CommonProgramFiles(x86)",
        "CommonProgramW6432",
        "COMPUTERNAME",
        "ComSpec",
        "DriverData",
        "HOMEDRIVE",
        "HOMEPATH",
        "LOCALAPPDATA",
        "LOGONSERVER",
        "NUMBER_OF_PROCESSORS",
        "OneDrive",
        "OneDriveCommercial",
        "OneDriveConsumer",
        "OS",
        "Path",
        "PATHEXT",
        "PROCESSOR_ARCHITECTURE",
        "PROCESSOR_IDENTIFIER",
        "PROCESSOR_LEVEL",
        "PROCESSOR_REVISION",
        "ProgramData",
        "ProgramFiles",
        "ProgramFiles(x86)",
        "ProgramW6432",
        "PUBLIC",
        "SESSIONNAME",
        "SystemDrive",
        "SystemRoot",
        "TEMP",
        "TMP",
        "USERDOMAIN",
        "USERDOMAIN_ROAMINGPROFILE",
        "USERNAME",
        "USERPROFILE",
        "windir",
    ];

    private static readonly HashSet<string> UnixAllowed =
    [
        with(StringComparer.Ordinal),
        "COLORTERM",
        "DBUS_SESSION_BUS_ADDRESS",
        "DESKTOP_SESSION",
        "DISPLAY",
        "GDMSESSION",
        "HOME",
        "LANG",
        "LANGUAGE",
        "LC_ALL",
        "LC_CTYPE",
        "LC_MESSAGES",
        "LOGNAME",
        "PATH",
        "PWD",
        "SHELL",
        "TERM",
        "TMPDIR",
        "USER",
        "WAYLAND_DISPLAY",
        "XAUTHORITY",
        "XDG_CACHE_HOME",
        "XDG_CONFIG_DIRS",
        "XDG_CONFIG_HOME",
        "XDG_CURRENT_DESKTOP",
        "XDG_DATA_DIRS",
        "XDG_DATA_HOME",
        "XDG_RUNTIME_DIR",
        "XDG_SESSION_CLASS",
        "XDG_SESSION_DESKTOP",
        "XDG_SESSION_TYPE",
    ];

    /// <summary>Filters <paramref name="source"/> to essential OS session variables, stripping dev, .NET, AlvorKit, and game overrides.</summary>
    internal static Dictionary<string, string> BuildCleanBaseline(
        IReadOnlyDictionary<string, string> source,
        bool isWindows)
    {
        var comparer = isWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var allowed = isWindows ? WindowsAllowed : UnixAllowed;
        var result = new Dictionary<string, string>(comparer);

        foreach (var entry in source)
        {
            if (allowed.Contains(entry.Key))
                result[entry.Key] = entry.Value;
        }

        return result;
    }

    /// <summary>Applies a scrubbed OS baseline environment to <paramref name="startInfo"/>.</summary>
    internal static void ApplyCleanEnvironment(ProcessStartInfo startInfo)
    {
        var current = new Dictionary<string, string>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key && entry.Value is string value)
                current[key] = value;
        }

        var baseline = BuildCleanBaseline(current, OperatingSystem.IsWindows());
        startInfo.Environment.Clear();

        foreach (var entry in baseline)
            startInfo.Environment[entry.Key] = entry.Value;
    }
}
