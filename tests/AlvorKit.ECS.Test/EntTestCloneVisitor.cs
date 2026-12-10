namespace AlvorKit;

/// <summary>Copies every sparse and archetypal component from one Ent onto a target without reflection or boxing.</summary>
internal class EntTestCloneVisitor(EntMut target) : IEntVisitor
{
    public void Visit<T, N>(in T value) => target.Set<T, N>(in value);

    public void VisitArchetypal<T, N, A>(in T value) => target.SetArchetypal<T, N, A>(in value);
}
