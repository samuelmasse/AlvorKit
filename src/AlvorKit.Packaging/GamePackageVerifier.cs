namespace AlvorKit;

/// <summary>Validates that packaged artifact directories contain the executable and no undeclared loose files.</summary>
internal static class GamePackageVerifier
{
    /// <summary>Returns validation violations for <paramref name="outputDirectory"/> against <paramref name="expectedRelativeFiles"/>.</summary>
    internal static IReadOnlyList<string> Verify(
        string outputDirectory,
        string executableFileName,
        IReadOnlySet<string> expectedRelativeFiles)
    {
        var violations = new List<string>();
        var executablePath = Path.Combine(outputDirectory, executableFileName);

        if (!File.Exists(executablePath))
            violations.Add($"Missing expected executable '{executableFileName}' in '{outputDirectory}'.");

        if (!Directory.Exists(outputDirectory))
            return violations;

        var expected = new HashSet<string>(expectedRelativeFiles, StringComparer.OrdinalIgnoreCase)
        {
            Normalize(executableFileName),
        };

        foreach (var file in Directory.EnumerateFiles(outputDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Normalize(Path.GetRelativePath(outputDirectory, file));

            if (!expected.Contains(relative))
                violations.Add($"Unexpected loose file in packaged output: '{relative}'.");
        }

        violations.Sort(StringComparer.Ordinal);
        return violations;
    }

    /// <summary>Normalizes a relative file path to forward slashes.</summary>
    internal static string Normalize(string relativePath) => relativePath.Replace('\\', '/').TrimStart('/');
}
