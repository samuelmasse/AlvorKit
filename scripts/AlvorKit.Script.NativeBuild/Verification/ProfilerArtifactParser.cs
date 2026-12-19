namespace AlvorKit;

/// <summary>Parses native toolchain inspection output and validates interception-profiler export and dependency contracts.</summary>
internal static class ProfilerArtifactParser
{
    /// <summary>Expected ABI version reported by <c>alvorkit_interception_get_abi_version</c>.</summary>
    public const uint ExpectedAbiVersion = 3;

    private static readonly Regex DumpbinExportPattern = new(@"^\s+\d+\s+[0-9A-Fa-f]+\s+[0-9A-Fa-f]+\s+(\S+)\s*$", RegexOptions.Compiled);
    private static readonly Regex DumpbinDependencyPattern = new(@"^\s+([A-Za-z0-9._-]+\.dll)\s*$", RegexOptions.Compiled);
    private static readonly Regex NmExportPattern = new(@"^(\S+)\s+[A-Za-z]\s+", RegexOptions.Compiled);
    private static readonly Regex ElfNeededPattern = new(@"\(NEEDED\).*\[([^\]]+)\]", RegexOptions.Compiled);
    private static readonly Regex MacLoadDylibPattern = new(
        @"^\s+cmd LC_(LOAD|LOAD_WEAK|REEXPORT|LOAD_UPWARD)_DYLIB\s*$",
        RegexOptions.Compiled);
    private static readonly Regex MacDylibNamePattern = new(@"^\s+name (\S+) \(offset \d+\)\s*$", RegexOptions.Compiled);

    /// <summary>Exact set of exported symbols required on every interception-profiler binary.</summary>
    public static IReadOnlyList<string> ExpectedExports { get; } =
    [
        "DllCanUnloadNow",
        "DllGetClassObject",
        "alvorkit_interception_begin_allocation_capture",
        "alvorkit_interception_end_allocation_capture",
        "alvorkit_interception_enqueue_generation",
        "alvorkit_interception_enqueue_install",
        "alvorkit_interception_enqueue_install_dispatch",
        "alvorkit_interception_enqueue_remove",
        "alvorkit_interception_get_abi_version",
        "alvorkit_interception_get_allocation_sample",
        "alvorkit_interception_get_capabilities",
        "alvorkit_interception_get_completion",
        "alvorkit_interception_get_generation_completion",
        "alvorkit_interception_get_loaded_method_body",
        "alvorkit_interception_get_profiler_state",
        "alvorkit_interception_get_relocation_result",
        "alvorkit_interception_resolve_allocation_frame",
    ];

    /// <summary>Returns the allowed runtime library dependencies for <paramref name="runtimeIdentifier"/>.</summary>
    public static IReadOnlyList<string> AllowedDependencies(string runtimeIdentifier) => runtimeIdentifier switch
    {
        "win-x64" => ["KERNEL32.dll", "OLE32.dll"],
        "linux-x64" => ["libc.so.6", "libdl.so.2", "libgcc_s.so.1", "libm.so.6", "libpthread.so.0", "libstdc++.so.6"],
        "linux-arm64" =>
        [
            "ld-linux-aarch64.so.1",
            "libc.so.6",
            "libdl.so.2",
            "libgcc_s.so.1",
            "libm.so.6",
            "libpthread.so.0",
            "libstdc++.so.6",
        ],
        "osx-arm64" => ["/usr/lib/libSystem.B.dylib", "/usr/lib/libc++.1.dylib"],
        _ => throw new ArgumentException($"Unsupported profiler runtime identifier '{runtimeIdentifier}'.", nameof(runtimeIdentifier)),
    };

    /// <summary>Extracts sorted unique exported symbols from <c>dumpbin /exports</c> output.</summary>
    public static IReadOnlyList<string> ParseDumpbinExports(string output) =>
        ParsePattern(output, DumpbinExportPattern);

    /// <summary>Extracts sorted unique DLL dependencies from <c>dumpbin /dependents</c> output.</summary>
    public static IReadOnlyList<string> ParseDumpbinDependencies(string output) =>
        ParsePattern(output, DumpbinDependencyPattern);

    /// <summary>Extracts sorted unique dynamic symbols from POSIX <c>nm</c> output.</summary>
    public static IReadOnlyList<string> ParseNmExports(string output) =>
        ParsePattern(output, NmExportPattern);

    /// <summary>Extracts sorted unique <c>NEEDED</c> shared libraries from <c>readelf -d</c> output.</summary>
    public static IReadOnlyList<string> ParseElfDependencies(string output) =>
        ParsePattern(output, ElfNeededPattern);

    /// <summary>Extracts sorted unique C-linkage symbols from macOS <c>nm -gUj</c> output.</summary>
    public static IReadOnlyList<string> ParseMacExports(string output)
    {
        var exports = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var rawLine in output.Split('\n'))
        {
            var name = rawLine.Trim();

            if (name.StartsWith('_'))
                exports.Add(name[1..]);
        }

        return [.. exports];
    }

    /// <summary>Extracts sorted unique linked dylib paths from macOS <c>otool -l</c> output.</summary>
    public static IReadOnlyList<string> ParseMacDependencies(string output)
    {
        var dependencies = new SortedSet<string>(StringComparer.Ordinal);
        var readingLoadCommand = false;

        foreach (var rawLine in output.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            if (MacLoadDylibPattern.IsMatch(line))
            {
                readingLoadCommand = true;
                continue;
            }

            if (!readingLoadCommand)
                continue;

            var match = MacDylibNamePattern.Match(line);

            if (match.Success)
            {
                dependencies.Add(match.Groups[1].Value);
                readingLoadCommand = false;
            }
        }

        return [.. dependencies];
    }

    /// <summary>Throws unless <paramref name="actual"/> matches <paramref name="expected"/> with no missing or extra entries.</summary>
    public static void AssertExactValues(string kind, IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        var expectedSet = expected.ToHashSet(StringComparer.Ordinal);
        var actualSet = actual.ToHashSet(StringComparer.Ordinal);
        var missing = expected.Where(item => !actualSet.Contains(item)).ToArray();
        var unexpected = actual.Where(item => !expectedSet.Contains(item)).ToArray();

        if (missing.Length > 0)
            throw new InvalidOperationException($"Profiler is missing {kind}: {string.Join(", ", missing)}");

        if (unexpected.Length > 0)
            throw new InvalidOperationException($"Profiler has unexpected {kind}: {string.Join(", ", unexpected)}");
    }

    /// <summary>Throws when <paramref name="actual"/> contains any entry outside <paramref name="allowed"/>.</summary>
    public static void AssertAllowedValues(string kind, IReadOnlyList<string> allowed, IReadOnlyList<string> actual)
    {
        var allowedSet = allowed.ToHashSet(StringComparer.Ordinal);
        var unexpected = actual.Where(item => !allowedSet.Contains(item)).ToArray();

        if (unexpected.Length > 0)
            throw new InvalidOperationException($"Profiler has unexpected {kind}: {string.Join(", ", unexpected)}");
    }

    private static IReadOnlyList<string> ParsePattern(string output, Regex pattern)
    {
        var values = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var rawLine in output.Split('\n'))
        {
            var match = pattern.Match(rawLine.TrimEnd('\r'));

            if (match.Success)
                values.Add(match.Groups[1].Value);
        }

        return [.. values];
    }
}
