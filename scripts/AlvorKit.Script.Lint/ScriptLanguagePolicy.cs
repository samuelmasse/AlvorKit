namespace AlvorKit;

/// <summary>Rejects disallowed shell and ad-hoc scripting files across AlvorKit and inheriting game repositories.</summary>
internal static class ScriptLanguagePolicy
{
    private const string AllowedFfmpegBuildScript = "native/ffmpeg/build-ffmpeg.sh";

    private static readonly HashSet<string> DisallowedExtensions =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".ps1",
        ".vbs",
        ".bat",
        ".cmd",
        ".py",
        ".sh",
    ];

    /// <summary>Returns repository-relative paths of disallowed script files in <paramref name="files"/>.</summary>
    public static IReadOnlyList<string> FindDisallowedScripts(string repoRoot, IEnumerable<string> files)
    {
        var isAlvorKit = File.Exists(Path.Combine(repoRoot, "AlvorKit.Packages.props"));

        return files
            .Where(file => IsDisallowed(file, isAlvorKit))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    private static bool IsDisallowed(string file, bool isAlvorKit)
    {
        var extension = Path.GetExtension(file);

        if (!DisallowedExtensions.Contains(extension))
            return false;

        if (isAlvorKit && string.Equals(file, AllowedFfmpegBuildScript, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }
}
