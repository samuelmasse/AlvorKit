namespace AlvorKit;

/// <summary>Zero-reflection ECS visitor extracting the internal <c>UiId</c> component from a live UI Ent.</summary>
internal class BridgeEngineUiIdVisitor : IEntVisitor
{
    private long uiId;
    private bool found;

    /// <summary>Reads the UI node identifier from <paramref name="ent"/>, or returns zero when absent.</summary>
    internal long Read(Ent ent)
    {
        uiId = 0;
        found = false;
        ent.Visit(this);
        return uiId;
    }

    /// <inheritdoc />
    public void Visit<T, N>(in T value)
    {
        if (found || typeof(T) != typeof(long))
            return;

        if (string.Equals(typeof(N).Name, "UiId", StringComparison.Ordinal))
        {
            uiId = Unsafe.As<T, long>(ref Unsafe.AsRef(in value));
            found = true;
        }
    }

    /// <inheritdoc />
    public void VisitArchetypal<T, N, A>(in T value) { }
}
