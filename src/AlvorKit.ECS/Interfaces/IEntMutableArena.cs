namespace AlvorKit;

/// <summary>Optional arena capability exposing lifetime-safe component mutation and Ent disposal through the arena's handle type.</summary>
public interface IEntMutableArena : IEntArena
{
    /// <summary>Invokes <paramref name="mutator"/> against <paramref name="ent"/> using this arena's native mutable handle.</summary>
    bool TryMutate(Ent ent, IEntMutator mutator);

    /// <summary>Disposes <paramref name="ent"/> when alive and owned by this arena.</summary>
    bool TryDispose(Ent ent);
}
