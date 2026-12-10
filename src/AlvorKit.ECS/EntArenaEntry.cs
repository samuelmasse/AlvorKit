namespace AlvorKit;

/// <summary>Pairs a diagnostic name with a live <see cref="IEntArena"/> exposed by an <see cref="IEntArenaSource"/>.</summary>
/// <param name="Name">Human-readable label distinguishing this arena among sibling arenas owned by the same service.</param>
/// <param name="Arena">Read-only view of the owned arena.</param>
public readonly record struct EntArenaEntry(string Name, IEntArena Arena);
