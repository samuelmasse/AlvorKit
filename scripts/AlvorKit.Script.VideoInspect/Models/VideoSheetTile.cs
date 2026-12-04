namespace AlvorKit;

/// <summary>Metadata for one tile placed inside a contact sheet.</summary>
internal readonly record struct VideoSheetTile(
    int SheetIndex,
    int TileIndex,
    long FrameIndex,
    double PtsSeconds,
    string? NearestMarker);
