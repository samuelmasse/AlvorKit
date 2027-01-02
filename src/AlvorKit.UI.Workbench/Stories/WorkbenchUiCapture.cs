namespace AlvorKit;

/// <summary>Captures a <see cref="BridgeUiCapture"/> snapshot directly from a live <see cref="UiRuntime"/> surface.</summary>
internal static class WorkbenchUiCapture
{
    private const int MaxTextLength = 120;
    private const string ArenaTypeName = "AlvorKit.UiRoot";

    /// <summary>Captures the node hierarchy and resolved screen bounds of <paramref name="surface"/>.</summary>
    internal static BridgeUiCapture Capture(UiRuntime ui, UiSurface surface)
    {
        if (!surface.Root.IsAlive)
            return new(1, 1, null, []);

        var viewport = surface.CurrentViewport;
        var scale = surface.CurrentScale;
        var name = surface == ui.Default ? "Default" : $"Order {surface.Order:0.##}";
        var arenaName = surface == ui.Default ? "UiRoot (Default)" : $"UiRoot (Order {surface.Order})";
        List<BridgeUiNodeCapture> nodes = [];
        HashSet<Ent> visited = [];
        var drawOrder = 0;

        Traverse(surface.Root, null, 0, viewport.Min, scale, name, nodes, visited, ref drawOrder);

        var width = Math.Max(1, (int)MathF.Ceiling(viewport.Max.X));
        var height = Math.Max(1, (int)MathF.Ceiling(viewport.Max.Y));
        var captured = new BridgeUiSurfaceCapture(
            name, surface.Order, scale, viewport, surface.Size, arenaName, ArenaTypeName, [.. nodes]);
        return new(width, height, null, [captured]);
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

        Classify(
            node, depth == 0, rootName,
            out var kind, out var label, out var text, out var layout, out var alignment, out var color, out var states);

        destination.Add(new(
            node, parent, depth, drawOrder++, label, kind, text, rect, screenRect,
            padding, margin, color, layout, alignment, states, children.Length, ReadUiKey(node)));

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

    private static void Classify(
        Ent ent,
        bool isRoot,
        string rootName,
        out string kind,
        out string label,
        out string? text,
        out string? layout,
        out string? alignment,
        out Vec4 color,
        out string[] states)
    {
        text = ReadText(ent);
        color = ent.HasColorFV ? ResolveSafe(() => ent.ColorFV.Resolve(), Vec4.Zero) : Vec4.Zero;
        var onAction = (ent.HasOnClickFV ? ent.OnClickFV.Resolve() : null) ?? (ent.HasOnPressFV ? ent.OnPressFV.Resolve() : null);
        var selectable = ent.HasIsSelectableFV && ResolveSafe(() => ent.IsSelectableFV.Resolve(), false);
        var focusable = ent.HasIsFocusableFV && ResolveSafe(() => ent.IsFocusableFV.Resolve(), false);
        var scrollable = ent.HasIsScrollableFV && ResolveSafe(() => ent.IsScrollableFV.Resolve(), false);
        var floating = IsFloating(ent);
        var disabled = (ent.HasIsDisabledFV && ResolveSafe(() => ent.IsDisabledFV.Resolve(), false))
            || (ent.HasIsDeletedFV && ResolveSafe(() => ent.IsDeletedFV.Resolve(), false));
        var interactive = selectable || focusable || scrollable || onAction != null;

        layout = ent.HasInnerLayoutFV ? FormatLayout(ResolveSafe(() => ent.InnerLayoutFV.Resolve(), InnerLayout.Board)) : null;
        alignment = ent.HasAlignmentFV ? FormatAlignment(ResolveSafe(() => ent.AlignmentFV.Resolve(), Alignment.None)) : null;

        if (isRoot)
        {
            kind = "Root";
            label = rootName;
        }
        else if (interactive)
        {
            kind = "Button";
            label = text != null ? $"\"{text}\"" : "Button";
        }
        else if (text != null)
        {
            kind = "Text";
            label = $"\"{text}\"";
        }
        else if (color.W > 0.0001f)
        {
            kind = "Panel";
            label = "Panel";
        }
        else
        {
            kind = "Box";
            label = "Box";
        }

        List<string> active = [];
        if (ent.HasIsHoveredR && ent.IsHoveredR) active.Add("hovered");
        if (ent.HasIsFocusedR && ent.IsFocusedR) active.Add("focused");
        if (floating) active.Add("floating");
        if (interactive) active.Add("interactive");
        if (scrollable) active.Add("scroll");
        if (disabled) active.Add("disabled");
        states = active.Count > 0 ? [.. active] : [];
    }

    private static string? ReadUiKey(Ent node)
    {
        if (!node.HasUiKeyFV)
            return null;

        var key = ResolveSafe(() => node.UiKeyFV.Resolve(), null);
        return string.IsNullOrWhiteSpace(key) ? null : key;
    }

    private static string? ReadText(Ent ent)
    {
        if (!ent.HasTextFV)
            return null;

        try
        {
            var span = ent.TextFV.Resolve();

            if (span.IsEmpty)
                return null;

            var text = span.ToString().Trim().Replace('\r', ' ').Replace('\n', ' ');

            if (text.Length == 0)
                return null;

            return text.Length <= MaxTextLength ? text : text[..(MaxTextLength - 1)] + "…";
        }
        catch
        {
            return null;
        }
    }

    private static bool IsFloating(Ent ent) =>
        ent.HasIsFloatingFV && ResolveSafe(() => ent.IsFloatingFV.Resolve(), false);

    private static string? FormatLayout(InnerLayout value) => value == InnerLayout.Board ? null : value.ToString();

    private static string? FormatAlignment(Alignment value) => value == Alignment.None ? null : value.ToString();

    private static T ResolveSafe<T>(Func<T> getter, T fallback)
    {
        try
        {
            return getter();
        }
        catch
        {
            return fallback;
        }
    }
}
