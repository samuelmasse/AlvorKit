namespace AlvorKit;

/// <summary>Captures live <see cref="UiRuntime"/> surfaces, draw-ordered node trees, and layout boxes for AlvorBridge.</summary>
/// <param name="canvas">Optional root drawable canvas reporting physical framebuffer dimensions.</param>
/// <param name="mouse">Optional root pointer device reporting live physical cursor coordinates.</param>
internal class BridgeEngineUiView(RootCanvas? canvas, RootMouse? mouse) : IBridgeUiView
{
    private const string ArenaTypeName = "AlvorKit.UiRoot";

    /// <inheritdoc />
    public bool HasUi(InjectorScope scope) => FindUiRuntime(scope) != null;

    /// <inheritdoc />
    public bool TryCaptureUi(InjectorScope scope, out BridgeUiCapture capture)
    {
        var ui = FindUiRuntime(scope);

        if (ui == null)
        {
            capture = default;
            return false;
        }

        var span = ui.Surfaces.Span;
        List<BridgeUiSurfaceCapture> surfaces = [];

        for (var i = 0; i < span.Length; i++)
        {
            var surface = span[i];

            if (!surface.Root.IsAlive)
                continue;

            var viewport = surface.CurrentViewport;
            var scale = surface.CurrentScale;
            var name = surface == ui.Default ? "Default" : $"Order {surface.Order:0.##}";
            var arenaName = surface == ui.Default ? "UiRoot (Default)" : $"UiRoot (Order {surface.Order})";
            List<BridgeUiNodeCapture> nodes = [];
            HashSet<Ent> visited = [];
            var drawOrder = 0;

            Traverse(surface.Root, null, 0, viewport.Min, scale, name, nodes, visited, ref drawOrder);

            surfaces.Add(new(
                name,
                surface.Order,
                scale,
                viewport,
                surface.Size,
                arenaName,
                ArenaTypeName,
                [.. nodes]));
        }

        var canvasSize = ResolveCanvasSize(surfaces);
        Vec2? pointer = mouse != null ? mouse.Position : null;
        capture = new(canvasSize.X, canvasSize.Y, pointer, [.. surfaces]);
        return true;
    }

    private static void Traverse(
        Ent node,
        Ent? parent,
        int depth,
        Vec2 viewportMin,
        float scale,
        string rootName,
        List<BridgeUiNodeCapture> destination,
        HashSet<Ent> visited,
        ref int drawOrder)
    {
        if (!node.IsAlive || !visited.Add(node))
            return;

        var pos = node.HasPositionR ? node.PositionR : Vec2.Zero;
        var size = node.HasSizeR ? node.SizeR : Vec2.Zero;
        var padding = node.HasPaddingR ? node.PaddingR : Vec4.Zero;
        var margin = node.HasMarginR ? node.MarginR : Vec4.Zero;
        var rect = new Box2(pos, pos + size);
        var screenMin = viewportMin + pos * scale;
        var screenRect = new Box2(screenMin, screenMin + size * scale);
        var children = node.HasNodesR ? node.NodesR : default;

        BridgeEngineUiDescriber.ClassifyNode(
            node, depth == 0, rootName,
            out var kind, out var label, out var text, out var layout, out var alignment, out var color, out var states);

        destination.Add(new(
            node,
            parent,
            depth,
            drawOrder++,
            label,
            kind,
            text,
            rect,
            screenRect,
            padding,
            margin,
            color,
            layout,
            alignment,
            states,
            children.Length,
            ReadUiKey(node)));

        var childSpan = children.Span;

        for (var i = 0; i < childSpan.Length; i++)
        {
            var child = (Ent)childSpan[i];

            if (!child.IsAlive || IsFloating(child))
                continue;

            Traverse(child, node, depth + 1, viewportMin, scale, rootName, destination, visited, ref drawOrder);
        }

        for (var i = 0; i < childSpan.Length; i++)
        {
            var child = (Ent)childSpan[i];

            if (!child.IsAlive || !IsFloating(child))
                continue;

            Traverse(child, node, depth + 1, viewportMin, scale, rootName, destination, visited, ref drawOrder);
        }
    }

    private Vec2i ResolveCanvasSize(List<BridgeUiSurfaceCapture> surfaces)
    {
        if (canvas != null && canvas.Size.X > 0 && canvas.Size.Y > 0)
            return new((int)canvas.Size.X, (int)canvas.Size.Y);

        var maxW = 1;
        var maxH = 1;

        for (var i = 0; i < surfaces.Count; i++)
        {
            maxW = Math.Max(maxW, (int)MathF.Ceiling(surfaces[i].Viewport.Max.X));
            maxH = Math.Max(maxH, (int)MathF.Ceiling(surfaces[i].Viewport.Max.Y));
        }

        return new(maxW, maxH);
    }

    private static UiRuntime? FindUiRuntime(InjectorScope scope)
    {
        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is UiRuntime ui)
                return ui;
        }

        return null;
    }

    /// <summary>Reads the optional semantic UI key assigned to <paramref name="node"/>, or null when unset.</summary>
    internal static string? ReadUiKey(Ent node)
    {
        if (!node.HasUiKeyFV)
            return null;

        var key = BridgeEngineUiDescriber.ResolveSafe(() => node.UiKeyFV.Resolve(), null);
        return string.IsNullOrWhiteSpace(key) ? null : key;
    }

    private static bool IsFloating(Ent ent) =>
        ent.HasIsFloatingFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsFloatingFV.Resolve(), false);
}
