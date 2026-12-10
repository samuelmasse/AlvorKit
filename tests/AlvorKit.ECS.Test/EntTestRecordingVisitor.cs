namespace AlvorKit;

/// <summary>Records visited sparse and archetypal component metadata and values for test assertions.</summary>
internal class EntTestRecordingVisitor : IEntVisitor
{
    private readonly List<(string Kind, Type NameType, Type ValueType, Type? GroupType, object? Value)> entries = [];

    internal IReadOnlyList<(string Kind, Type NameType, Type ValueType, Type? GroupType, object? Value)> Entries => entries;

    public void Visit<T, N>(in T value) =>
        entries.Add(("sparse", typeof(N), typeof(T), null, value));

    public void VisitArchetypal<T, N, A>(in T value) =>
        entries.Add(("archetypal", typeof(N), typeof(T), typeof(A), value));

    internal void Clear() => entries.Clear();
}
