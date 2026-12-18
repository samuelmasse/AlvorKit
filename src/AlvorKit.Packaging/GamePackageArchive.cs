namespace AlvorKit;

/// <summary>Creates distributable <c>.zip</c> and <c>.tar.gz</c> archives from packaged artifact directories.</summary>
internal static class GamePackageArchive
{
    private const UnixFileMode ExecutableMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
    private const UnixFileMode FileMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    /// <summary>Writes a platform-appropriate archive (<c>.zip</c> for Windows, <c>.tar.gz</c> for Unix) next to <paramref name="outputDirectory"/>.</summary>
    internal static string Create(string outputDirectory, string archiveDirectory, string artifactName, string runtime, string executableFileName)
    {
        Directory.CreateDirectory(archiveDirectory);

        if (GamePackageRuntimes.IsWindows(runtime))
            return CreateZip(outputDirectory, archiveDirectory, artifactName, runtime);

        return CreateTarGz(outputDirectory, archiveDirectory, artifactName, runtime, executableFileName);
    }

    private static string CreateZip(string outputDirectory, string archiveDirectory, string artifactName, string runtime)
    {
        var archivePath = Path.Combine(archiveDirectory, $"{artifactName}-{runtime}.zip");

        if (File.Exists(archivePath))
            File.Delete(archivePath);

        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);

        foreach (var file in EnumerateSortedFiles(outputDirectory))
        {
            var relative = Path.GetRelativePath(outputDirectory, file).Replace('\\', '/');
            archive.CreateEntryFromFile(file, $"{artifactName}/{relative}", CompressionLevel.Optimal);
        }

        return archivePath;
    }

    private static string CreateTarGz(
        string outputDirectory,
        string archiveDirectory,
        string artifactName,
        string runtime,
        string executableFileName)
    {
        var archivePath = Path.Combine(archiveDirectory, $"{artifactName}-{runtime}.tar.gz");

        if (File.Exists(archivePath))
            File.Delete(archivePath);

        using var fileStream = File.Create(archivePath);
        using var gzipStream = new GZipStream(fileStream, CompressionLevel.Optimal);
        using var writer = new TarWriter(gzipStream, TarEntryFormat.Pax);

        foreach (var file in EnumerateSortedFiles(outputDirectory))
        {
            var relative = Path.GetRelativePath(outputDirectory, file).Replace('\\', '/');
            var entry = new PaxTarEntry(TarEntryType.RegularFile, $"{artifactName}/{relative}");
            entry.Mode = string.Equals(relative, executableFileName, StringComparison.Ordinal) ? ExecutableMode : FileMode;

            using var content = File.OpenRead(file);
            entry.DataStream = content;
            writer.WriteEntry(entry);
        }

        return archivePath;
    }

    private static string[] EnumerateSortedFiles(string directory)
    {
        var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
        files.AsSpan().Sort(StringComparer.Ordinal);
        return files;
    }
}
