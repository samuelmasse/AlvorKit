namespace AlvorKit;

/// <summary>Cached parsed syntax tree and filesystem metadata for one source file in a reloadable project.</summary>
/// <param name="FullPath">Canonical absolute path to the source file.</param>
/// <param name="LastWriteUtcTicks">Last observed UTC modification timestamp ticks.</param>
/// <param name="Length">Last observed file byte length.</param>
/// <param name="Text">UTF-8 source text parsed into <paramref name="Tree"/>.</param>
/// <param name="Tree">Parsed Roslyn <see cref="SyntaxTree"/>.</param>
internal readonly record struct WorkbenchCachedSource(
    string FullPath,
    long LastWriteUtcTicks,
    long Length,
    string Text,
    SyntaxTree Tree);
