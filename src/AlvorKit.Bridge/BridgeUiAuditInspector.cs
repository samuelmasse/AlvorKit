namespace AlvorKit;

/// <summary>Runs registered UI auditors by walking a target scope and its ancestors for an active UI runtime.</summary>
internal static class BridgeUiAuditInspector
{
    /// <summary>Audits live UI surfaces owned by <paramref name="scopeId"/> or an ancestor scope, or null if unknown.</summary>
    internal static BridgeUiAuditReport? InspectAudit(
        InjectorScopeGraph graph,
        BridgeExtensions extensions,
        long scopeId,
        string? storyOverride)
    {
        var graphSnapshot = graph.Snapshot(true);
        var targetNode = FindNode(graphSnapshot.Nodes, scopeId);

        if (targetNode == null)
            return null;

        if (!extensions.HasUiAuditors)
            return new("0x0@1.0", storyOverride ?? "", 0, 0, 0, []);

        var current = targetNode;

        while (current != null)
        {
            if (graph.TryGetActiveScope(current.Id, out var scope) && extensions.TryAuditUi(scope, out var report))
            {
                if (!string.IsNullOrEmpty(storyOverride) && string.IsNullOrEmpty(report.Story))
                    report = report with { Story = storyOverride };

                return report;
            }

            current = current.ParentId is { } parentId ? FindNode(graphSnapshot.Nodes, parentId.Value) : null;
        }

        return new("0x0@1.0", storyOverride ?? "", 0, 0, 0, []);
    }

    private static InjectorScopeGraphNodeSnapshot? FindNode(InjectorScopeGraphNodeSnapshot[] nodes, long scopeId)
    {
        for (var i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Id.Value == scopeId)
                return nodes[i];
        }

        return null;
    }
}
