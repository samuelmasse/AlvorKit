namespace AlvorKit;

/// <summary>Provides a non-generic read-only view of an Indexed Ent bag's dense membership.</summary>
public interface IEntIdxBag
{
    /// <summary>Gets the current number of maintained members.</summary>
    int Count { get; }

    /// <summary>Gets the borrowed dense membership span, invalidated by membership changes.</summary>
    ReadOnlySpan<EntMutIdx> Ents { get; }

    /// <summary>Returns whether the supplied Ent currently belongs to this bag.</summary>
    bool Contains(EntMutIdx ent);

    /// <summary>Returns whether the supplied read-only Ent currently belongs to this bag in O(1) time.</summary>
    bool Contains(Ent ent);
}
