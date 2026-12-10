namespace AlvorKit;

/// <summary>Read-only contract shared by all Ent handle types.</summary>
public interface IEnt
{
    /// <summary>Gets the opaque identity handle for this Ent.</summary>
    EntHandle Handle { get; }

    /// <summary>Gets whether this handle still refers to a live allocation.</summary>
    bool IsAlive { get; }

    /// <summary>Gets a sparse component value or default when absent.</summary>
    T? Get<T, N>();

    /// <summary>Returns whether this Ent currently has a sparse component.</summary>
    bool Has<T, N>();

    /// <summary>Gets an archetypal component or the default value when this Ent does not have it.</summary>
    T? GetArchetypal<T, N, A>();

    /// <summary>Returns whether this Ent has an archetypal component in group <typeparamref name="A"/>.</summary>
    bool HasArchetypal<T, N, A>();

    /// <summary>Visits every sparse and archetypal component currently present on this Ent without boxing.</summary>
    void Visit(IEntVisitor visitor);
}
