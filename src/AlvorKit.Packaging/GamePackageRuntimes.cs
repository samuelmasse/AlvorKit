namespace AlvorKit;

/// <summary>Standard runtime identifier sets and host platform helpers for game packaging.</summary>
public static class GamePackageRuntimes
{
    /// <summary>Default desktop distribution runtime identifiers.</summary>
    public static readonly IReadOnlyList<string> Desktop = ["win-x64", "linux-x64", "osx-arm64"];

    /// <summary>Default dedicated server distribution runtime identifiers.</summary>
    public static readonly IReadOnlyList<string> Server = ["win-x64", "linux-x64", "linux-arm64", "osx-arm64"];

    /// <summary>Returns the normalized runtime identifier for the current host machine.</summary>
    public static string CurrentHost()
    {
        var arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            Architecture.Arm => "arm",
            _ => throw new PlatformNotSupportedException($"Unsupported CPU architecture '{RuntimeInformation.ProcessArchitecture}'."),
        };

        if (OperatingSystem.IsWindows())
            return $"win-{arch}";

        if (OperatingSystem.IsLinux())
            return $"linux-{arch}";

        if (OperatingSystem.IsMacOS())
            return $"osx-{arch}";

        throw new PlatformNotSupportedException("Unsupported host operating system for game packaging.");
    }

    /// <summary>Returns whether <paramref name="runtime"/> targets Windows.</summary>
    public static bool IsWindows(string runtime) => runtime.StartsWith("win-", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns the platform executable filename for <paramref name="executableName"/> and <paramref name="runtime"/>.</summary>
    public static string ExecutableFileName(string executableName, string runtime) =>
        IsWindows(runtime) ? $"{executableName}.exe" : executableName;
}
