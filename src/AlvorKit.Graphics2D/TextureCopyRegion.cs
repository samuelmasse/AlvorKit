namespace AlvorKit;

/// <summary>Describes one top-left-origin pixel rectangle copy between two textures.</summary>
/// <param name="SourceOrigin">Top-left pixel origin inside the source texture.</param>
/// <param name="DestinationOrigin">Top-left pixel origin inside the destination texture.</param>
/// <param name="Size">Width and height of the rectangle in pixels.</param>
public readonly record struct TextureCopyRegion(Vec2u SourceOrigin, Vec2u DestinationOrigin, Vec2u Size);
