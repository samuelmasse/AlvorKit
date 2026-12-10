namespace AlvorKit;

/// <summary>Wire-safe summary of one <see cref="IEntArena"/> discovered inside a tracked scope.</summary>
/// <param name="Name">Human-readable display name for this arena (for example, service short name or UI surface name).</param>
/// <param name="Type">Full CLR name of the owning arena or source service implementation type.</param>
/// <param name="IsAlive">Whether the arena still owns its allocated Ents.</param>
/// <param name="Allocated">Current number of live Ent allocations in this arena.</param>
public record BridgeArenaInfo(string Name, string Type, bool IsAlive, int Allocated);
