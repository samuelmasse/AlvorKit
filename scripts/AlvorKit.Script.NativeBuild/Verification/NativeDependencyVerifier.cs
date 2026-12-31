namespace AlvorKit;

/// <summary>Parses and validates native library dependency and architecture inspection output.</summary>
internal static class NativeDependencyVerifier
{
    /// <summary>Extracts ELF shared library names from <c>readelf -d</c> or <c>llvm-readobj --elf-output-style=GNU -d</c>.</summary>
    public static IReadOnlyList<string> ElfDependencies(string readElfOutput) =>
        [.. readElfOutput.Split('\n').Select(TryElfDependency).OfType<string>()];

    /// <summary>Throws when an ELF dependency is outside the platform allow-list.</summary>
    public static void EnsureElfDependenciesAllowed(IEnumerable<string> dependencies, IEnumerable<string> allowedDependencies)
    {
        var allowed = allowedDependencies.ToHashSet(StringComparer.Ordinal);

        foreach (var dependency in dependencies)
        {
            if (dependency.StartsWith("ld-linux", StringComparison.Ordinal))
                continue;

            if (!allowed.Contains(dependency))
                throw new InvalidOperationException($"Unexpected dependency: {dependency}");
        }
    }

    /// <summary>Extracts imported DLL names from <c>llvm-readobj --coff-imports</c> output.</summary>
    public static IReadOnlyList<string> PeDependencies(string llvmReadObjOutput) =>
        [.. llvmReadObjOutput.Split('\n').Select(TryPeDependency).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Throws when a Windows DLL imports dynamic VC++ runtime DLLs instead of using static CRT.</summary>
    public static void EnsureStaticWindowsCrt(IEnumerable<string> dependencies)
    {
        foreach (var dependency in dependencies)
        {
            if (dependency.Contains("VCRUNTIME", StringComparison.OrdinalIgnoreCase)
                || dependency.Contains("MSVCP", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"DLL depends on dynamic VC++ runtime ({dependency}) - static CRT did not take.");
        }
    }

    /// <summary>Returns true when <c>llvm-readobj --file-headers</c> matches the requested macOS target architecture.</summary>
    public static bool MachOArchitectureMatches(string llvmReadObjOutput, TargetRid target)
    {
        var expectedArch = target.Architecture switch
        {
            TargetArchitecture.Arm64 => "aarch64",
            TargetArchitecture.X64 => "x86_64",
            _ => throw new PlatformNotSupportedException($"{target.Value} is not a macOS RID."),
        };

        return llvmReadObjOutput.Contains($"Arch: {expectedArch}", StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryElfDependency(string line)
    {
        const string marker = "Shared library: [";
        var start = line.IndexOf(marker, StringComparison.Ordinal);

        if (start < 0)
            return null;

        start += marker.Length;
        var end = line.IndexOf(']', start);
        return end > start ? line[start..end] : null;
    }

    private static string? TryPeDependency(string line)
    {
        var trimmed = line.Trim();

        if (!trimmed.StartsWith("Name:", StringComparison.Ordinal))
            return null;

        var value = trimmed["Name:".Length..].Trim();
        return value.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? value : null;
    }
}
