namespace AlvorKit;

/// <summary>Records component marker types and values observed during Indexed Ent visitation.</summary>
internal class EntIdxRecordingVisitor : IEntVisitor
{
    private readonly List<(string Kind, Type NameType, Type? GroupType, object? Value)> entries = [];

    internal IReadOnlyList<(string Kind, Type NameType, Type? GroupType, object? Value)> Entries => entries;

    public void Visit<T, N>(in T value) => entries.Add(("sparse", typeof(N), null, value));

    public void VisitArchetypal<T, N, A>(in T value) => entries.Add(("archetypal", typeof(N), typeof(A), value));

    internal void Clear() => entries.Clear();
}
