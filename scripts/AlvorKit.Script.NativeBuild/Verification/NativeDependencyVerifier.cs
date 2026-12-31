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

    /// <summary>Extracts the <c>LC_ID_DYLIB</c> install name from <c>llvm-objdump --macho --private-headers</c>.</summary>
    public static string? MachOInstallName(string privateHeadersOutput) =>
        MachOLoadCommandNames(privateHeadersOutput, ["LC_ID_DYLIB"]).FirstOrDefault();

    /// <summary>Extracts dependent dylib names from <c>llvm-objdump --macho --private-headers</c>.</summary>
    public static IReadOnlyList<string> MachOLoadDylibs(string privateHeadersOutput) =>
        MachOLoadCommandNames(privateHeadersOutput, ["LC_LOAD_DYLIB", "LC_LOAD_WEAK_DYLIB", "LC_REEXPORT_DYLIB"]);

    /// <summary>Returns true when <c>llvm-objdump --macho --private-headers</c> reports a non-empty <c>LC_CODE_SIGNATURE</c>.</summary>
    public static bool MachOHasCodeSignature(string privateHeadersOutput)
    {
        var inSignature = false;

        foreach (var rawLine in privateHeadersOutput.Split('\n'))
        {
            var trimmed = rawLine.Trim();

            if (trimmed.StartsWith("cmd ", StringComparison.Ordinal))
            {
                inSignature = trimmed.EndsWith("LC_CODE_SIGNATURE", StringComparison.Ordinal);
                continue;
            }

            if (inSignature && trimmed.StartsWith("datasize ", StringComparison.Ordinal))
            {
                var sizeText = trimmed["datasize ".Length..].Trim();
                return long.TryParse(sizeText, out var size) && size > 0;
            }
        }

        return false;
    }

    /// <summary>Validates Mach-O install names, dylib paths, and required ARM64 ad-hoc code signatures.</summary>
    public static void EnsureValidMachO(string privateHeadersOutput, string outputFile, TargetRid target)
    {
        var installName = MachOInstallName(privateHeadersOutput);

        if (!string.IsNullOrEmpty(installName) && installName.Contains('\\', StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Mach-O install name for {outputFile} contains a Windows backslash: {installName}");

        foreach (var dependency in MachOLoadDylibs(privateHeadersOutput))
        {
            if (dependency.Contains('\\', StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Mach-O dependency for {outputFile} contains a Windows backslash: {dependency}");
        }

        if (target.Architecture == TargetArchitecture.Arm64 && !MachOHasCodeSignature(privateHeadersOutput))
            throw new InvalidOperationException(
                $"Mach-O ARM64 binary {outputFile} is missing an ad-hoc LC_CODE_SIGNATURE load command.");
    }

    private static IReadOnlyList<string> MachOLoadCommandNames(string privateHeadersOutput, string[] commandNames)
    {
        List<string> names = [];
        var active = false;

        foreach (var rawLine in privateHeadersOutput.Split('\n'))
        {
            var trimmed = rawLine.Trim();

            if (trimmed.StartsWith("cmd ", StringComparison.Ordinal))
            {
                var cmd = trimmed["cmd ".Length..].Trim();
                active = commandNames.Contains(cmd, StringComparer.Ordinal);
                continue;
            }

            if (!active || !trimmed.StartsWith("name ", StringComparison.Ordinal))
                continue;

            var value = trimmed["name ".Length..].Trim();
            var offsetMarker = value.LastIndexOf(" (offset ", StringComparison.Ordinal);

            if (offsetMarker > 0)
                value = value[..offsetMarker].Trim();

            if (!string.IsNullOrEmpty(value))
                names.Add(value);

            active = false;
        }

        return names;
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
