namespace AlvorKit;

/// <summary>Per-platform build settings for a native library.</summary>
internal class PlatformBuildConfig
{
    /// <summary>Linux packages installed for every target on the platform.</summary>
    public string[] Packages { get; init; } = [];

    /// <summary>Linux packages installed only for native x64 or arm64 builds.</summary>
    public string[] NativePackages { get; init; } = [];

    /// <summary>Linux packages installed only for linux-arm cross builds.</summary>
    public string[] ArmPackages { get; init; } = [];

    /// <summary>Optional dpkg architecture added before installing linux-arm packages.</summary>
    public string? ArmArchitecture { get; init; }

    /// <summary>Optional CMake generator name such as <c>Ninja</c>.</summary>
    public string? CMakeGenerator { get; init; }

    /// <summary>Optional macOS deployment target version (defaults to <c>11.0</c>).</summary>
    public string? MacDeploymentTarget { get; init; }

    /// <summary>Additional CMake configure options.</summary>
    public string[] CMakeOptions { get; init; } = [];

    /// <summary>Optional explicit CMake build targets passed to <c>cmake --build --target</c>.</summary>
    public string[] CMakeTargets { get; init; } = [];

    /// <summary>Additional CMake configure options keyed by runtime identifier.</summary>
    public Dictionary<string, string[]> RidCMakeOptions { get; init; } = [];

    /// <summary>Optional explicit MSVC toolset versions keyed by Windows runtime identifier (e.g. <c>14.44</c>).</summary>
    public Dictionary<string, string> RidMsvcToolset { get; init; } = [];

    /// <summary>Environment variables applied to build processes on this platform.</summary>
    public Dictionary<string, string> Environment { get; init; } = [];

    /// <summary>Environment variable overrides keyed by runtime identifier.</summary>
    public Dictionary<string, Dictionary<string, string>> RidEnvironment { get; init; } = [];

    /// <summary>Path to a single built CMake output relative to the build directory.</summary>
    public string? CMakeOutput { get; init; }

    /// <summary>Multiple built CMake output paths relative to the build directory (supports <c>{tag}</c>).</summary>
    public string[] CMakeOutputs { get; init; } = [];

    /// <summary>Native link libraries passed to direct compiler builds.</summary>
    public string[] LinkLibraries { get; init; } = [];

    /// <summary>ELF shared library names allowed in Linux verification.</summary>
    public string[] AllowedDependencies { get; init; } = [];

    /// <summary>Returns the Linux packages needed for the selected target.</summary>
    public IEnumerable<string> LinuxPackages(TargetRid target) =>
        target.Architecture == TargetArchitecture.Arm
            ? Packages.Concat(ArmPackages)
            : Packages.Concat(NativePackages);

    /// <summary>Returns common and RID-specific CMake configure options.</summary>
    public IEnumerable<string> CMakeOptionsFor(TargetRid target) =>
        RidCMakeOptions.TryGetValue(target.Value, out var ridOptions)
            ? CMakeOptions.Concat(ridOptions)
            : CMakeOptions;

    /// <summary>Returns an explicit MSVC toolset version for <paramref name="target"/>, or null to use the default.</summary>
    public string? MsvcToolsetFor(TargetRid target) =>
        RidMsvcToolset.TryGetValue(target.Value, out var toolset) && !string.IsNullOrWhiteSpace(toolset)
            ? toolset
            : null;

    /// <summary>Returns common environment variables with matching RID values applied last.</summary>
    public IReadOnlyDictionary<string, string> EnvironmentFor(TargetRid target)
    {
        if (!RidEnvironment.TryGetValue(target.Value, out var ridEnvironment))
            return Environment;

        var result = new Dictionary<string, string>(Environment, StringComparer.Ordinal);

        foreach (var (name, value) in ridEnvironment)
            result[name] = value;

        return result;
    }
}
