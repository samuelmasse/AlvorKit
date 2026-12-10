namespace AlvorKit;

/// <summary>Zero-boxing ECS visitor collecting live directional Ent references for spatial relationship lines.</summary>
/// <param name="scopeId">Tracked scope identifier owning the visited Ents.</param>
/// <param name="entTable">Bridge identifier map used to resolve target Ent IDs.</param>
internal class BridgeSpatialLinkVisitor(long scopeId, BridgeEntTable entTable) : IEntVisitor
{
    private const int MaxLinksPerEnt = 8;

    private readonly List<BridgeSpatialLink> links = [];
    private Ent sourceEnt;

    /// <summary>Resets collected links before visiting <paramref name="source"/>.</summary>
    internal void Reset(Ent source)
    {
        links.Clear();
        sourceEnt = source;
    }

    /// <summary>Returns the collected links as an array.</summary>
    internal BridgeSpatialLink[] BuildLinks() => links.Count == 0 ? [] : [.. links];

    /// <inheritdoc />
    public void Visit<T, N>(in T value) => Capture<T, N>(in value);

    /// <inheritdoc />
    public void VisitArchetypal<T, N, A>(in T value) => Capture<T, N>(in value);

    private void Capture<T, N>(in T value)
    {
        if (links.Count >= MaxLinksPerEnt)
            return;

        if (!BridgeEntReferenceWriter.TryReadEnt(in value, out var target) || !target.IsAlive || target.Equals(sourceEnt))
            return;

        var targetId = entTable.GetOrAssignId(scopeId, target);
        links.Add(new(BridgeComponentMeta<N>.ShortName, targetId));
    }
}
