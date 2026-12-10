namespace AlvorKit;

/// <summary>Zero-boxing ECS visitor capturing formatted component values for a single inspected Ent.</summary>
/// <param name="scopeId">Owning scope identifier used when linking referenced Ents.</param>
/// <param name="entTable">Per-scope opaque Ent identifier table.</param>
/// <param name="extensions">Registered bridge extensions checked for custom editable value parsers.</param>
internal class BridgeEntDetailVisitor(long scopeId, BridgeEntTable entTable, BridgeExtensions extensions) : IEntVisitor
{
    private readonly List<BridgeEntComponentInfo> components = [];

    /// <inheritdoc />
    public void Visit<T, N>(in T value)
    {
        var (display, json) = BridgeValueWriter.Format(in value, scopeId, entTable);
        var type = typeof(T);
        components.Add(new(
            BridgeComponentMeta<N>.DisplayName,
            BridgeComponentMeta<N>.GroupName,
            "Sparse",
            type.FullName ?? type.Name,
            display,
            json,
            extensions.CanParseValue(type),
            extensions.GetEnumNames(type)));
    }

    /// <inheritdoc />
    public void VisitArchetypal<T, N, A>(in T value)
    {
        var (display, json) = BridgeValueWriter.Format(in value, scopeId, entTable);
        var type = typeof(T);
        components.Add(new(
            BridgeComponentMeta<N, A>.DisplayName,
            BridgeComponentMeta<N, A>.GroupName,
            "Archetypal",
            type.FullName ?? type.Name,
            display,
            json,
            extensions.CanParseValue(type),
            extensions.GetEnumNames(type)));
    }

    /// <summary>Returns the collected component details sorted alphabetically by display name.</summary>
    internal BridgeEntComponentInfo[] BuildSorted()
    {
        var result = components.ToArray();
        result.AsSpan().Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Name, right.Name));
        return result;
    }
}
