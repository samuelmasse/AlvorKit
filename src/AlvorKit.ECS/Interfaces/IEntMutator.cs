namespace AlvorKit;

/// <summary>Receives strongly-typed, unboxed mutation callbacks for sparse or archetypal component slots.</summary>
public interface IEntMutator
{
    /// <summary>Attempts to mutate sparse component <typeparamref name="T"/>/<typeparamref name="N"/> on <paramref name="ent"/>.</summary>
    bool Mutate<TEnt, T, N>(TEnt ent) where TEnt : IEntMut;

    /// <summary>Attempts to mutate archetypal component <typeparamref name="T"/>/<typeparamref name="N"/> in group <typeparamref name="A"/>.</summary>
    bool MutateArchetypal<TEnt, T, N, A>(TEnt ent) where TEnt : IEntMut;
}
