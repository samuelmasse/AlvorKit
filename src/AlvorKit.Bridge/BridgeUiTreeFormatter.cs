namespace AlvorKit;

/// <summary>Formats concise indented UI tree summaries for <see cref="BridgeUiLocator"/>.</summary>
internal static class BridgeUiTreeFormatter
{
    private const float MinVisibleExtent = 0.5f;

    /// <summary>Formats an indented tree listing for all surfaces in <paramref name="capture"/>.</summary>
    internal static string Format(BridgeUiCapture capture, bool visibleOnly)
    {
        var sb = new StringBuilder();

        for (var s = 0; s < capture.Surfaces.Length; s++)
        {
            var surface = capture.Surfaces[s];
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Surface[{0}] \"{1}\" {2:0}x{3:0} scale={4:0.0##} ({5} nodes)\n",
                s,
                surface.Name,
                surface.Viewport.Size.X,
                surface.Viewport.Size.Y,
                surface.Scale,
                surface.Nodes.Length);

            for (var i = 0; i < surface.Nodes.Length; i++)
            {
                var node = surface.Nodes[i];

                if (visibleOnly && !BridgeUiLocator.IsVisible(surface, node))
                    continue;

                AppendNodeLine(
                    sb, node.Depth + 1, node.Kind, node.Label, node.UiKey, node.Text,
                    node.Rect.Min.X, node.Rect.Min.Y, node.Rect.Size.X, node.Rect.Size.Y, node.States);
            }
        }

        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>Formats an indented tree listing for a wire <see cref="BridgeUiSnapshot"/>.</summary>
    internal static string Format(BridgeUiSnapshot snapshot, bool visibleOnly)
    {
        var sb = new StringBuilder();

        for (var s = 0; s < snapshot.Surfaces.Length; s++)
        {
            var surface = snapshot.Surfaces[s];
            var vpW = surface.Viewport.Length >= 4 ? surface.Viewport[2] : 0f;
            var vpH = surface.Viewport.Length >= 4 ? surface.Viewport[3] : 0f;
            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "Surface[{0}] \"{1}\" {2:0}x{3:0} scale={4:0.0##} ({5} nodes)\n",
                surface.Index,
                surface.Name,
                vpW,
                vpH,
                surface.Scale,
                surface.NodeCount);

            for (var i = 0; i < surface.Nodes.Length; i++)
            {
                var node = surface.Nodes[i];

                if (visibleOnly && !IsSnapshotNodeVisible(surface, node))
                    continue;

                var rx = node.Rect.Length >= 4 ? node.Rect[0] : 0f;
                var ry = node.Rect.Length >= 4 ? node.Rect[1] : 0f;
                var rw = node.Rect.Length >= 4 ? node.Rect[2] : 0f;
                var rh = node.Rect.Length >= 4 ? node.Rect[3] : 0f;
                AppendNodeLine(sb, node.Depth + 1, node.Kind, node.Label, node.UiKey, node.Text, rx, ry, rw, rh, node.States);
            }
        }

        return sb.ToString().TrimEnd('\n');
    }

    private static bool IsSnapshotNodeVisible(BridgeUiSurface surface, BridgeUiNode node)
    {
        if (BridgeUiLocator.HasState(node.States, "disabled") || node.Rect.Length < 4 || node.ScreenRect.Length < 4)
            return false;

        if (node.Rect[2] <= MinVisibleExtent || node.Rect[3] <= MinVisibleExtent)
            return false;

        if (node.ScreenRect[2] <= MinVisibleExtent || node.ScreenRect[3] <= MinVisibleExtent)
            return false;

        if (surface.Viewport.Length < 4)
            return true;

        var sx0 = node.ScreenRect[0];
        var sy0 = node.ScreenRect[1];
        var sx1 = sx0 + node.ScreenRect[2];
        var sy1 = sy0 + node.ScreenRect[3];
        var vx0 = surface.Viewport[0];
        var vy0 = surface.Viewport[1];
        var vx1 = vx0 + surface.Viewport[2];
        var vy1 = vy0 + surface.Viewport[3];
        return sx1 > vx0 && sx0 < vx1 && sy1 > vy0 && sy0 < vy1;
    }

    private static void AppendNodeLine(
        StringBuilder sb,
        int indent,
        string kind,
        string label,
        string? uiKey,
        string? text,
        float x,
        float y,
        float w,
        float h,
        string[] states)
    {
        sb.Append(' ', indent * 2);
        sb.Append(kind).Append(' ').Append(label);

        if (!string.IsNullOrEmpty(uiKey))
            sb.Append(" #").Append(uiKey);

        if (!string.IsNullOrEmpty(text) && !label.Contains(text, StringComparison.Ordinal))
            sb.Append(" text=\"").Append(text).Append('"');

        sb.AppendFormat(CultureInfo.InvariantCulture, " [{0:0.#},{1:0.#} {2:0.#}x{3:0.#}]", x, y, w, h);

        if (states.Length > 0)
            sb.Append(" (").Append(string.Join(',', states)).Append(')');

        sb.Append('\n');
    }
}
