namespace AlvorKit;

/// <summary>Recorded timestamp and byte length of one shader input or transitive dependency file.</summary>
internal record ShaderDependencyStamp(string Path, long Length, long LastWriteUtcTicks);
