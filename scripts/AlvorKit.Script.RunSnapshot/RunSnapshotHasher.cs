namespace AlvorKit;

/// <summary>Computes deterministic SHA-256 fingerprints over build output directories.</summary>
internal static class RunSnapshotHasher
{
    private const int FingerprintBytes = 8;

    /// <summary>Computes a 16-hex-character fingerprint for the snapshot inputs.</summary>
    internal static string Compute(
        string outDir,
        string assemblyName,
        IReadOnlyList<string> relativeFiles,
        string appHostPath)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> meta = stackalloc byte[16];
        var contentFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            $"{assemblyName}.dll",
            $"{assemblyName}.deps.json",
            $"{assemblyName}.runtimeconfig.json",
        };

        foreach (var relative in relativeFiles)
        {
            var fullPath = Path.Combine(outDir, relative);
            var info = new FileInfo(fullPath);
            AppendUtf8(hash, relative.Replace('\\', '/'));
            BinaryPrimitives.WriteInt64LittleEndian(meta[..8], info.Length);
            BinaryPrimitives.WriteInt64LittleEndian(meta[8..], info.LastWriteTimeUtc.Ticks);
            hash.AppendData(meta);

            if (contentFiles.Contains(relative))
                AppendFileBytes(hash, fullPath);
        }

        if (!string.IsNullOrEmpty(appHostPath) && File.Exists(appHostPath))
        {
            AppendUtf8(hash, "__apphost__");
            AppendFileBytes(hash, appHostPath);
        }

        Span<byte> digest = stackalloc byte[32];
        hash.GetHashAndReset(digest);
        return Convert.ToHexStringLower(digest[..FingerprintBytes]);
    }

    private static void AppendUtf8(IncrementalHash hash, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(len, bytes.Length);
        hash.AppendData(len);
        hash.AppendData(bytes);
    }

    private static void AppendFileBytes(IncrementalHash hash, string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buffer = new byte[16384];
        int read;

        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            hash.AppendData(buffer.AsSpan(0, read));
    }
}
