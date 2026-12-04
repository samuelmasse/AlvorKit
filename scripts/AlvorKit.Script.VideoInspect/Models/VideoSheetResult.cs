namespace AlvorKit;

/// <summary>Result of generating contact sheets for a time range.</summary>
internal readonly record struct VideoSheetResult(
    string MediaPath,
    string OutputDir,
    string ManifestPath,
    int SheetCount,
    int TileCount,
    string[] SheetPaths);
