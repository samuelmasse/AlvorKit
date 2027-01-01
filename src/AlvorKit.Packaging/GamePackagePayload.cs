namespace AlvorKit;

/// <summary>Copies declared base resources, built-in mods, manifests, and extra files into a packaged artifact directory.</summary>
internal static class GamePackagePayload
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Copies declared payloads for <paramref name="artifact"/> targeting <paramref name="runtime"/> into
    /// <paramref name="outputDir"/> and returns their relative paths.
    /// </summary>
    internal static HashSet<string> Copy(string repositoryRoot, GameArtifactSpec artifact, string runtime, string outputDir)
    {
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (artifact.ResourceDirectory != null)
        {
            var sourceDir = ResolveRepoPath(repositoryRoot, artifact.ResourceDirectory);

            if (Directory.Exists(sourceDir))
                CopyTrackedDirectory(sourceDir, outputDir, outputDir, [], expected);
        }

        if (artifact.Mods.Count > 0)
            CopyMods(repositoryRoot, artifact.Mods, outputDir, expected);

        foreach (var extra in artifact.ExtraFiles)
        {
            if (extra.Runtime != null && !string.Equals(extra.Runtime, runtime, StringComparison.OrdinalIgnoreCase))
                continue;

            var source = ResolveRepoPath(repositoryRoot, extra.SourcePath);
            var target = Path.Combine(outputDir, extra.TargetPath.Replace('/', Path.DirectorySeparatorChar));
            var targetDir = Path.GetDirectoryName(target);

            if (!string.IsNullOrEmpty(targetDir))
                Directory.CreateDirectory(targetDir);

            File.Copy(source, target, overwrite: true);
            expected.Add(GamePackageVerifier.Normalize(extra.TargetPath));
        }

        return expected;
    }

    private static void CopyMods(string repositoryRoot, IReadOnlyList<GameModSpec> mods, string outputDir, HashSet<string> expected)
    {
        var loadOrder = new string[mods.Count];

        for (var i = 0; i < mods.Count; i++)
        {
            var mod = mods[i];
            loadOrder[i] = mod.Name;
            var modDir = Path.Combine(outputDir, "Mods", mod.Name);
            Directory.CreateDirectory(modDir);

            foreach (var assembly in mod.Assemblies)
            {
                var sourceDll = ResolveRepoPath(repositoryRoot, assembly.SourcePath);

                if (!File.Exists(sourceDll))
                    throw new FileNotFoundException($"Expected compiled mod assembly at '{sourceDll}'.", sourceDll);

                var destDll = Path.Combine(modDir, assembly.TargetFileName);
                File.Copy(sourceDll, destDll, overwrite: true);
                expected.Add(GamePackageVerifier.Normalize(Path.GetRelativePath(outputDir, destDll)));
            }

            if (mod.ManifestFileName != null)
            {
                var manifestPath = Path.Combine(modDir, mod.ManifestFileName);
                File.WriteAllLines(manifestPath, mod.ManifestLines, Utf8NoBom);
                expected.Add(GamePackageVerifier.Normalize(Path.GetRelativePath(outputDir, manifestPath)));
            }

            if (mod.ResourceDirectory != null)
            {
                var sourceRes = ResolveRepoPath(repositoryRoot, mod.ResourceDirectory);

                if (Directory.Exists(sourceRes))
                {
                    var destRes = mod.ResourceTargetSubdirectory == null
                        ? modDir
                        : Path.Combine(modDir, mod.ResourceTargetSubdirectory.Replace('/', Path.DirectorySeparatorChar));
                    CopyTrackedDirectory(sourceRes, destRes, outputDir, mod.ExcludedResourceDirectories, expected);
                }
            }
        }

        var loadPath = Path.Combine(outputDir, "Load.txt");
        File.WriteAllLines(loadPath, loadOrder, Utf8NoBom);
        expected.Add("Load.txt");
    }

    private static void CopyTrackedDirectory(
        string sourceDirectory,
        string destinationDirectory,
        string outputRoot,
        IReadOnlyList<string> excludedSubdirectories,
        HashSet<string> expected)
    {
        var excluded = excludedSubdirectories.Count == 0
            ? null
            : new HashSet<string>(excludedSubdirectories, StringComparer.OrdinalIgnoreCase);
        CopyTrackedCore(sourceDirectory, destinationDirectory, outputRoot, excluded, expected);
    }

    private static void CopyTrackedCore(
        string sourceDirectory,
        string destinationDirectory,
        string outputRoot,
        HashSet<string>? excluded,
        HashSet<string> expected)
    {
        Directory.CreateDirectory(destinationDirectory);

        foreach (var file in Directory.EnumerateFiles(sourceDirectory))
        {
            var destFile = Path.Combine(destinationDirectory, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
            expected.Add(GamePackageVerifier.Normalize(Path.GetRelativePath(outputRoot, destFile)));
        }

        foreach (var directory in Directory.EnumerateDirectories(sourceDirectory))
        {
            var name = Path.GetFileName(directory);

            if (excluded != null && excluded.Contains(name))
                continue;

            CopyTrackedCore(directory, Path.Combine(destinationDirectory, name), outputRoot, excluded, expected);
        }
    }

    internal static string ResolveRepoPath(string repositoryRoot, string relativePath) =>
        Path.GetFullPath(Path.Combine(repositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
}
