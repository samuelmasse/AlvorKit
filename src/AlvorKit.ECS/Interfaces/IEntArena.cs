namespace AlvorKit;

/// <summary>Provides a read-only view of an arena's liveness, allocation count, and live Ents.</summary>
public interface IEntArena
{
    /// <summary>Gets whether the arena still owns its allocated Ents.</summary>
    bool IsAlive { get; }

    /// <summary>Gets the number of live Ent allocations currently owned by this arena.</summary>
    int Allocated { get; }

    /// <summary>Gets an allocation-free enumerable over all live Ents owned by this arena.</summary>
    EntEnumerable Ents { get; }
}
