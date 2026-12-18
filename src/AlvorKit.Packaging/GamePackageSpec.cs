namespace AlvorKit;

/// <summary>Describes all packaged artifacts owned by a game repository.</summary>
/// <param name="GameName">Primary game identifier matching <c>src/&lt;GameName&gt;</c>.</param>
/// <param name="Artifacts">Ordered artifacts produced by packaging; the first entry is the default runnable artifact.</param>
public record GamePackageSpec(string GameName, IReadOnlyList<GameArtifactSpec> Artifacts)
{
    /// <summary>Creates the standard single-desktop-executable package spec for <paramref name="gameName"/>.</summary>
    public static GamePackageSpec Default(string gameName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameName);
        return new(gameName, [GameArtifactSpec.Desktop(gameName, $"src/{gameName}/{gameName}.csproj")]);
    }

    /// <summary>Discovers the standard single-desktop-executable package spec from a game checkout root.</summary>
    public static GamePackageSpec Discover(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        var srcDir = Path.Combine(repositoryRoot, "src");

        if (!Directory.Exists(srcDir))
            throw new DirectoryNotFoundException($"Could not find 'src' directory under '{repositoryRoot}'.");

        var matches = new List<string>();

        foreach (var dir in Directory.EnumerateDirectories(srcDir))
        {
            var name = Path.GetFileName(dir);
            var csproj = Path.Combine(dir, $"{name}.csproj");

            if (!File.Exists(csproj))
                continue;

            var doc = XDocument.Load(csproj);
            var referencesLoop = doc.Descendants("ProjectReference")
                .Select(element => element.Attribute("Include")?.Value)
                .Any(path => path != null && path.Replace('\\', '/').EndsWith("AlvorKit.Engine.Loop.csproj", StringComparison.OrdinalIgnoreCase));

            if (referencesLoop)
                matches.Add(name);
        }

        if (matches.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly one desktop game executable under '{srcDir}', found {matches.Count}. "
                + "Pass an explicit GamePackageSpec to GamePackager.");
        }

        return Default(matches[0]);
    }
}
