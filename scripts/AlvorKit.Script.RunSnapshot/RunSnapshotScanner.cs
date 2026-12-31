namespace AlvorKit;

/// <summary>Scans build output directories in a single metadata pass while filtering non-runtime and foreign-RID assets.</summary>
internal static class RunSnapshotScanner
{
    private const string CurrentFileName = ".current";

    private static readonly string HostRid = ResolveHostRid();
    private static readonly string HostRidFamily = ResolveHostRidFamily();
    private static readonly HashSet<string> ExcludedTopDirs =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".daemon", "Cache", "Data", "Logs", "Saves", "World",
    ];
    private static readonly HashSet<string> ExcludedRootFiles =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "Config.toml", "Server.toml",
    ];

    /// <summary>Scans <paramref name="rootDir"/> once and returns sorted snapshot entries.</summary>
    internal static List<SnapshotFileEntry> ScanEntries(string rootDir, string excludedRootExe, bool filterRuntimeAssets)
    {
        var prefixLen = rootDir.Length + 1;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var enumerable = new FileSystemEnumerable<SnapshotFileEntry>(
            rootDir,
            (ref entry) =>
            {
                var full = entry.ToFullPath();
                return new(full[prefixLen..], full, entry.Length, entry.LastWriteTimeUtc.Ticks);
            },
            options)
        {
            ShouldRecursePredicate = (ref entry) =>
                !ShouldSkipDirectory(rootDir, prefixLen, entry.Directory, entry.FileName, filterRuntimeAssets),
            ShouldIncludePredicate = static (ref entry) => !entry.IsDirectory,
        };

        var files = new List<SnapshotFileEntry>(256);

        foreach (var item in enumerable)
        {
            if (filterRuntimeAssets && ShouldExcludeFile(item.RelativePath, excludedRootExe))
                continue;

            files.Add(item);
        }

        files.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath));
        return files;
    }

    private static bool ShouldSkipDirectory(
        string rootDir, int prefixLen, ReadOnlySpan<char> parentDir, ReadOnlySpan<char> name, bool filterRuntimeAssets)
    {
        if (parentDir.Length == rootDir.Length)
            return ExcludedTopDirs.Contains(name.ToString());

        if (!filterRuntimeAssets || HostRid.Length == 0 || parentDir.Length <= prefixLen)
            return false;

        if (parentDir[prefixLen..].Equals("runtimes", StringComparison.OrdinalIgnoreCase))
            return !IsAllowedHostRid(name);

        return false;
    }

    private static bool IsAllowedHostRid(ReadOnlySpan<char> rid)
    {
        if (rid.Equals(HostRid, StringComparison.OrdinalIgnoreCase))
            return true;

        if (rid.Equals(HostRidFamily, StringComparison.OrdinalIgnoreCase))
            return true;

        return HostRidFamily != "win" && rid.Equals("unix", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ShouldExcludeFile(string relative, string excludedRootExe)
    {
        if (relative.EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
            return true;

        if (relative.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            return true;

        if (relative.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) >= 0)
            return false;

        if (ExcludedRootFiles.Contains(relative))
            return true;

        if (string.Equals(relative, CurrentFileName, StringComparison.OrdinalIgnoreCase))
            return true;

        if (relative.StartsWith(".current.", StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.IsNullOrEmpty(excludedRootExe))
            return false;

        if (string.Equals(relative, excludedRootExe, StringComparison.OrdinalIgnoreCase))
            return true;

        return relative.StartsWith($"{excludedRootExe}.", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveHostRid()
    {
        var family = ResolveHostRidFamily();

        if (family.Length == 0)
            return string.Empty;

        return RuntimeInformation.OSArchitecture switch
        {
            Architecture.X64 => $"{family}-x64",
            Architecture.Arm64 => $"{family}-arm64",
            Architecture.X86 => $"{family}-x86",
            Architecture.Arm => $"{family}-arm",
            _ => string.Empty,
        };
    }

    private static string ResolveHostRidFamily()
    {
        if (OperatingSystem.IsWindows())
            return "win";

        if (OperatingSystem.IsLinux())
            return "linux";

        return OperatingSystem.IsMacOS() ? "osx" : string.Empty;
    }
}
