namespace AlvorKit;

/// <summary>Downloads and extracts upstream source archives or clones pinned Git repositories when not already cached.</summary>
internal static class SourceArchiveFetcher
{
    /// <summary>Plans the Git clone command when <paramref name="library"/> uses <c>sourceGitUrl</c>.</summary>
    public static CommandSpec? PlanGitClone(LibraryBuildContext library)
    {
        if (string.IsNullOrWhiteSpace(library.Metadata.SourceGitUrl))
            return null;

        var gitTag = library.ReplaceVersionTokens(library.Metadata.SourceGitTag ?? "v{tag}");
        var gitUrl = library.ReplaceVersionTokens(library.Metadata.SourceGitUrl);
        List<string> args = ["clone", "--depth", "1", "--branch", gitTag];

        if (library.Metadata.SourceSubmodules)
            args.AddRange(["--recurse-submodules", "--shallow-submodules"]);

        args.Add(gitUrl);
        args.Add(library.SourceDirectory);
        return new("git", args);
    }

    /// <summary>Ensures the source directory exists for a library.</summary>
    public static async Task EnsureSourceAsync(LibraryBuildContext library, IProcessRunner processRunner)
    {
        if (Directory.Exists(library.SourceDirectory))
            return;

        var gitClone = PlanGitClone(library);

        if (gitClone != null)
        {
            Directory.CreateDirectory(library.WorkRoot);
            Console.WriteLine($"Cloning {library.Metadata.SourceGitUrl}");
            await processRunner.RunAsync(gitClone);
            return;
        }

        if (library.Metadata.SourceUrl == null)
            throw new FileNotFoundException($"{library.SourceDirectory} not found and no sourceUrl or sourceGitUrl configured.");

        Directory.CreateDirectory(library.WorkRoot);
        var url = library.ReplaceVersionTokens(library.Metadata.SourceUrl);
        Console.WriteLine($"Fetching {url}");
        using var http = new HttpClient();
        await using var archive = new GZipStream(await http.GetStreamAsync(url), CompressionMode.Decompress);
        await TarFile.ExtractToDirectoryAsync(archive, library.WorkRoot, overwriteFiles: true);
    }
}
