namespace AlvorKit;

/// <summary>Mutable contract shared by owning and borrowed mutable Ent handles.</summary>
public interface IEntMut : IEnt
{
    /// <summary>Sets or overwrites a sparse component value.</summary>
    void Set<T, N>(in T value);

    /// <summary>Removes a sparse component and returns whether it was present.</summary>
    bool Unset<T, N>();

    /// <summary>Clears this Ent through the handle's lifetime contract without releasing its allocation.</summary>
    void Clear() => EntMutate.ClearComponents(this);

    /// <summary>Overwrites or structurally adds an archetypal component.</summary>
    void SetArchetypal<T, N, A>(in T value);

    /// <summary>Structurally removes an archetypal component and returns whether it was present.</summary>
    bool UnsetArchetypal<T, N, A>();
}
