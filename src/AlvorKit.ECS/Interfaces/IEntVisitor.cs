namespace AlvorKit;

/// <summary>Receives strongly-typed, unboxed read callbacks for each component present on an Ent.</summary>
public interface IEntVisitor
{
    /// <summary>Visits one present sparse component without boxing its value.</summary>
    void Visit<T, N>(in T value);

    /// <summary>Visits one present archetypal component in group <typeparamref name="A"/> without boxing its value.</summary>
    void VisitArchetypal<T, N, A>(in T value);
}
