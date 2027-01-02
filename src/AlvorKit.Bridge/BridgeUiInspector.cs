namespace AlvorKit;

/// <summary>Builds wire-safe UI Debug View snapshots by walking a scope and its ancestors for an active UI runtime.</summary>
internal static class BridgeUiInspector
{
    /// <summary>Returns whether <paramref name="scopeId"/> or an active ancestor scope exposes live UI inspection.</summary>
    internal static bool HasUi(InjectorScopeGraph graph, BridgeExtensions extensions, long scopeId)
    {
        if (!extensions.HasUiViews)
            return false;

        var snapshot = graph.Snapshot(true);
        var current = FindNode(snapshot.Nodes, scopeId);

        while (current != null)
        {
            if (graph.TryGetActiveScope(current.Id, out var scope) && extensions.HasUi(scope))
                return true;

            current = current.ParentId is { } parentId ? FindNode(snapshot.Nodes, parentId.Value) : null;
        }

        return false;
    }

    /// <summary>Captures live UI surfaces for <paramref name="scopeId"/> (or an owning ancestor), or null if unknown.</summary>
    internal static BridgeUiSnapshot? InspectUi(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId)
    {
        var graphSnapshot = graph.Snapshot(true);
        var targetNode = FindNode(graphSnapshot.Nodes, scopeId);

        if (targetNode == null)
            return null;

        if (!extensions.HasUiViews)
            return EmptySnapshot(targetNode, extensions.HasFrameCapture);

        var current = targetNode;
        BridgeUiCapture capture = default;
        long uiScopeId = 0;
        var found = false;

        while (current != null)
        {
            if (graph.TryGetActiveScope(current.Id, out var scope) && extensions.TryCaptureUi(scope, out capture))
            {
                uiScopeId = current.Id.Value;
                found = true;
                break;
            }

            current = current.ParentId is { } parentId ? FindNode(graphSnapshot.Nodes, parentId.Value) : null;
        }

        if (!found)
            return EmptySnapshot(targetNode, extensions.HasFrameCapture);

        var surfaces = new BridgeUiSurface[capture.Surfaces.Length];
        string? hoveredId = null;
        string? focusedId = null;
        var totalNodes = 0;

        for (var s = 0; s < capture.Surfaces.Length; s++)
        {
            var src = capture.Surfaces[s];
            var nodes = new BridgeUiNode[src.Nodes.Length];
            totalNodes += src.Nodes.Length;

            for (var n = 0; n < src.Nodes.Length; n++)
            {
                var node = src.Nodes[n];
                var id = entTable.GetOrAssignId(uiScopeId, node.Ent, src.ArenaName, src.ArenaType, node.Label, node.Kind);
                string? parentId = node.Parent is { IsAlive: true } parent
                    ? entTable.GetOrAssignId(uiScopeId, parent, src.ArenaName, src.ArenaType, null, null)
                    : null;

                if (hoveredId == null && HasState(node.States, "hovered"))
                    hoveredId = id;

                if (focusedId == null && HasState(node.States, "focused"))
                    focusedId = id;

                nodes[n] = new(
                    id,
                    parentId,
                    node.Depth,
                    node.DrawOrder,
                    node.Label,
                    node.Kind,
                    node.Text,
                    ToRect(node.Rect),
                    ToRect(node.ScreenRect),
                    ToNonZeroVec4(node.Padding),
                    ToNonZeroVec4(node.Margin),
                    node.Color.W > 0.0001f ? ToVec4(node.Color) : null,
                    node.Layout,
                    node.Alignment,
                    node.States,
                    node.ChildCount,
                    node.UiKey);
            }

            surfaces[s] = new(
                s,
                src.Name,
                src.Order,
                src.Scale,
                ToRect(src.Viewport),
                [src.LogicalSize.X, src.LogicalSize.Y],
                nodes.Length,
                nodes);
        }

        float[]? mouse = capture.MousePosition is { } pos ? [pos.X, pos.Y] : null;

        return new(
            scopeId,
            uiScopeId,
            targetNode.ScopeType,
            targetNode.Label,
            targetNode.Lifecycle.ToString(),
            true,
            extensions.HasFrameCapture,
            Math.Max(1, capture.CanvasWidth),
            Math.Max(1, capture.CanvasHeight),
            mouse,
            hoveredId,
            focusedId,
            totalNodes,
            surfaces);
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

    private static bool HasState(string[] states, string target)
    {
        for (var i = 0; i < states.Length; i++)
        {
            if (states[i].Equals(target, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static float[] ToRect(Box2 box) => [box.Min.X, box.Min.Y, box.Size.X, box.Size.Y];

    private static float[]? ToNonZeroVec4(Vec4 value) =>
        value.X != 0f || value.Y != 0f || value.Z != 0f || value.W != 0f ? ToVec4(value) : null;

    private static float[] ToVec4(Vec4 value) => [value.X, value.Y, value.Z, value.W];

    private static BridgeUiSnapshot EmptySnapshot(InjectorScopeGraphNodeSnapshot node, bool hasFrameCapture) =>
        new(
            node.Id.Value, 0, node.ScopeType, node.Label, node.Lifecycle.ToString(),
            false, hasFrameCapture, 0, 0, null, null, null, 0, []);
}
