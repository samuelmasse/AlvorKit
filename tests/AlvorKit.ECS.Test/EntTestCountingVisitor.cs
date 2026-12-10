namespace AlvorKit;

/// <summary>Counts visited sparse and archetypal components without boxing or allocating.</summary>
internal class EntTestCountingVisitor : IEntVisitor
{
    private int sparseCount;
    private int archetypalCount;
    private int intSum;

    internal int SparseCount => sparseCount;
    internal int ArchetypalCount => archetypalCount;
    internal int IntSum => intSum;

    public void Visit<T, N>(in T value)
    {
        sparseCount++;

        if (typeof(T) == typeof(int))
            intSum += Unsafe.As<T, int>(ref Unsafe.AsRef(in value));
    }

    public void VisitArchetypal<T, N, A>(in T value)
    {
        archetypalCount++;

        if (typeof(T) == typeof(int))
            intSum += Unsafe.As<T, int>(ref Unsafe.AsRef(in value));
    }

    internal void Reset()
    {
        sparseCount = 0;
        archetypalCount = 0;
        intSum = 0;
    }
}
