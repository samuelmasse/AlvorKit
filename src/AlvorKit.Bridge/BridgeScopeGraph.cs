namespace AlvorKit;

/// <summary>Wire-safe snapshot of a running process's tracked injector scope hierarchy.</summary>
/// <param name="Revision">Monotonic graph revision incremented on every scope lifecycle or label change.</param>
/// <param name="RootId">Identifier of the root scope node.</param>
/// <param name="Nodes">Ordered scope nodes included in this snapshot.</param>
public record BridgeScopeGraph(long Revision, long RootId, BridgeScopeNode[] Nodes)
{
    /// <summary>Projects an immutable injector scope graph snapshot and live service/Ent counts into a wire-safe payload.</summary>
    internal static BridgeScopeGraph From(InjectorScopeGraph graph, InjectorScopeGraphSnapshot snapshot)
    {
        var nodes = new BridgeScopeNode[snapshot.Nodes.Length];

        for (var i = 0; i < snapshot.Nodes.Length; i++)
        {
            var node = snapshot.Nodes[i];
            var (serviceCount, entCount) = node.Lifecycle == InjectorScopeLifecycle.Ended
                ? (0, 0)
                : BridgeServiceInspector.CountScope(graph, node.Id);
            nodes[i] = BridgeScopeNode.From(node, serviceCount, entCount);
        }

        return new(snapshot.Revision, snapshot.RootId.Value, nodes);
    }

    /// <summary>Returns whether two scope graph snapshots have identical structure, labels, and live service/Ent counts.</summary>
    internal static bool StructurallyEqual(BridgeScopeGraph left, BridgeScopeGraph right)
    {
        if (left.Revision != right.Revision || left.RootId != right.RootId || left.Nodes.Length != right.Nodes.Length)
            return false;

        for (var i = 0; i < left.Nodes.Length; i++)
        {
            if (!left.Nodes[i].Equals(right.Nodes[i]))
                return false;
        }

        return true;
    }
}
