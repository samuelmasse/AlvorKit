namespace AlvorKit;

/// <summary>Delta of added, modified, and removed <c>.cs</c> files found while scanning a reloadable project directory.</summary>
/// <param name="Added">Newly created source file paths.</param>
/// <param name="Modified">Existing source file paths whose content changed.</param>
/// <param name="Removed">Previously cached source file paths deleted from disk.</param>
/// <param name="ChangedPaths">Combined list of all added, modified, and removed file paths.</param>
internal readonly record struct WorkbenchSourceScan(
    string[] Added,
    string[] Modified,
    string[] Removed,
    string[] ChangedPaths)
{
    /// <summary>Gets whether any source file was added, modified, or removed.</summary>
    internal bool HasChanges => ChangedPaths.Length > 0;
}
