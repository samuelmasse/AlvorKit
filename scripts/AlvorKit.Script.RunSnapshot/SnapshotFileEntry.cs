namespace AlvorKit;

/// <summary>Cached file metadata gathered during a single directory enumeration pass.</summary>
/// <param name="RelativePath">Path relative to the scanned root directory.</param>
/// <param name="FullPath">Full normalized filesystem path.</param>
/// <param name="Length">File size in bytes.</param>
/// <param name="WriteTicks">UTC last-write timestamp in ticks.</param>
internal readonly record struct SnapshotFileEntry(string RelativePath, string FullPath, long Length, long WriteTicks);
