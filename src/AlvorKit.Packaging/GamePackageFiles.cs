namespace AlvorKit;

/// <summary>Filesystem helpers for locating Git roots, staging outside Git, and copying resource trees.</summary>
internal static class GamePackageFiles
{
    /// <summary>Finds the enclosing Git repository root from process startup and working directories.</summary>
    internal static string FindRepositoryRoot() =>
        FindGitRoot(AppContext.BaseDirectory)
        ?? FindGitRoot(Environment.CurrentDirectory)
        ?? throw new DirectoryNotFoundException("Could not locate Git repository root from current or executable directory.");

    /// <summary>Walks ancestors of <paramref name="startPath"/> until a <c>.git</c> marker is found.</summary>
    internal static string? FindGitRoot(string startPath)
    {
        for (var current = new DirectoryInfo(Path.GetFullPath(startPath)); current != null; current = current.Parent)
        {
            var gitPath = Path.Combine(current.FullName, ".git");

            if (Directory.Exists(gitPath) || File.Exists(gitPath))
                return current.FullName;
        }

        return null;
    }

    /// <summary>Deletes <paramref name="path"/> recursively if it exists, then creates an empty directory.</summary>
    internal static void ResetDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);

        Directory.CreateDirectory(path);
    }

    /// <summary>Copies all files from <paramref name="sourceDirectory"/> into <paramref name="destinationDirectory"/>.</summary>
    internal static void CopyDirectory(
        string sourceDirectory,
        string destinationDirectory,
        IReadOnlyList<string> excludedSubdirectories)
    {
        var excluded = excludedSubdirectories.Count == 0
            ? null
            : new HashSet<string>(excludedSubdirectories, StringComparer.OrdinalIgnoreCase);
        CopyDirectoryCore(sourceDirectory, destinationDirectory, excluded);
    }

    /// <summary>Stages a packaged artifact into a clean directory outside the Git repository.</summary>
    internal static string StageForRun(string sourceDirectory, string artifactName)
    {
        var stageRoot = Path.Combine(Path.GetTempPath(), "AlvorPackageRun", artifactName);
        ResetDirectory(stageRoot);
        CopyDirectory(sourceDirectory, stageRoot, []);
        return stageRoot;
    }

    private static void CopyDirectoryCore(
        string sourceDirectory,
        string destinationDirectory,
        HashSet<string>? excluded)
    {
        Directory.CreateDirectory(destinationDirectory);

        foreach (var file in Directory.EnumerateFiles(sourceDirectory))
            File.Copy(file, Path.Combine(destinationDirectory, Path.GetFileName(file)), overwrite: true);

        foreach (var directory in Directory.EnumerateDirectories(sourceDirectory))
        {
            var name = Path.GetFileName(directory);

            if (excluded != null && excluded.Contains(name))
                continue;

            CopyDirectoryCore(directory, Path.Combine(destinationDirectory, name), excluded);
        }
    }
}
