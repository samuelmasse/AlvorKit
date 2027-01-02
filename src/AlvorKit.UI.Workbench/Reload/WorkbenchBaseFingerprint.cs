namespace AlvorKit;

/// <summary>Computes deterministic <see cref="SHA256"/> fingerprints for Tier C base-ABI identity and manifest filenames.</summary>
public static class WorkbenchBaseFingerprint
{
    private const int ProjectHashHexLength = 16;

    /// <summary>Computes a deterministic lowercase hex prefix of the <see cref="SHA256"/> hash of <paramref name="projectPath"/>.</summary>
    public static string HashProjectPath(string projectPath)
    {
        var canonical = Path.GetFullPath(projectPath);

        if (OperatingSystem.IsWindows())
            canonical = canonical.ToLowerInvariant();

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(digest).ToLowerInvariant()[..ProjectHashHexLength];
    }

    /// <summary>Computes a deterministic <see cref="SHA256"/> fingerprint over DLLs in <paramref name="baseDirectory"/>.</summary>
    public static string Compute(string baseDirectory, IReadOnlySet<string> excludedReloadableNames)
    {
        if (!Directory.Exists(baseDirectory))
            return Convert.ToHexString(SHA256.HashData([])).ToLowerInvariant();

        var files = Directory.GetFiles(baseDirectory, "*.dll", SearchOption.TopDirectoryOnly);
        files.AsSpan().Sort(StringComparer.OrdinalIgnoreCase);

        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> metadata = stackalloc byte[16];

        for (var i = 0; i < files.Length; i++)
        {
            var path = files[i];
            var assemblyName = Path.GetFileNameWithoutExtension(path);

            if (excludedReloadableNames.Contains(assemblyName))
                continue;

            var info = new FileInfo(path);
            var nameBytes = Encoding.UTF8.GetBytes(Path.GetFileName(path).ToLowerInvariant());
            hasher.AppendData(nameBytes);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(metadata[..8], info.Length);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(metadata[8..16], info.LastWriteTimeUtc.Ticks);
            hasher.AppendData(metadata);
        }

        return Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>Computes a deterministic <see cref="SHA256"/> fingerprint over <see cref="AppContext.BaseDirectory"/>.</summary>
    public static string ComputeCurrentProcess(ReadOnlySpan<WorkbenchReloadableProject> reloadableProjects)
    {
        HashSet<string> excluded = [with(StringComparer.OrdinalIgnoreCase)];

        for (var i = 0; i < reloadableProjects.Length; i++)
            excluded.Add(reloadableProjects[i].AssemblyName);

        return Compute(AppContext.BaseDirectory, excluded);
    }
}
