namespace AlvorKit;

/// <summary>Build manifest loaded from native/&lt;library&gt;/conf/native-build.yml.</summary>
internal class NativeBuildConfig
{
    /// <summary>Build strategy name: <c>single-c</c>, <c>cmake</c>, or <c>moltenvk</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Uses the checked-in native library directory as CMake source instead of
    /// downloading or mutating an upstream archive.
    /// </summary>
    public bool RepositorySource { get; init; }

    /// <summary>Optional native library base name for native-only packages without <c>conf/bindgen.yml</c>.</summary>
    public string? NativeLibrary { get; init; }

    /// <summary>Optional work directory under <c>out/native-work</c> for native-only packages.</summary>
    public string? WorkDir { get; init; }

    /// <summary>Optional extracted or cloned source directory name for native-only packages.</summary>
    public string? SourceDir { get; init; }

    /// <summary>Optional upstream source tarball URL for native-only packages.</summary>
    public string? SourceUrl { get; init; }

    /// <summary>Optional upstream Git repository URL for native-only packages.</summary>
    public string? SourceGitUrl { get; init; }

    /// <summary>Optional Git tag expression (supports <c>{tag}</c>) for <see cref="SourceGitUrl"/>.</summary>
    public string? SourceGitTag { get; init; }

    /// <summary>Clones Git submodules recursively when true.</summary>
    public bool SourceSubmodules { get; init; }

    /// <summary>Windows-specific build settings.</summary>
    public PlatformBuildConfig Windows { get; init; } = new();

    /// <summary>Linux-specific build settings.</summary>
    public PlatformBuildConfig Linux { get; init; } = new();

    /// <summary>macOS-specific build settings.</summary>
    public PlatformBuildConfig MacOS { get; init; } = new();

    /// <summary>Text replacements applied to the extracted upstream source before building.</summary>
    public SourcePatchConfig[] SourcePatches { get; init; } = [];

    /// <summary>Returns settings for the requested operating system.</summary>
    public PlatformBuildConfig Platform(TargetOperatingSystem operatingSystem) =>
        operatingSystem switch
        {
            TargetOperatingSystem.Windows => Windows,
            TargetOperatingSystem.Linux => Linux,
            TargetOperatingSystem.MacOS => MacOS,
            _ => throw new PlatformNotSupportedException()
        };
}
