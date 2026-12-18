namespace AlvorKit;

/// <summary>
/// Builds a clipped vertical viewport, content list, wheel behavior, and a proportional scrollbar.
/// Callers remain responsible for styling and populating the returned viewport and content nodes.
/// </summary>
public class BlendScrollView(BlendStyle s)
{
    private const float DefaultWheelStep = 48f;
    private const float ScrollbarWidth = 5f;
    private const float MinimumThumbHeight = 18f;

    /// <summary>Builds a vertical scroll view and returns its independently resettable state.</summary>
    public BlendScrollHandle Create(EntMut parent, out EntMut viewport, out EntMut content) =>
        Create(parent, out viewport, out content, DefaultWheelStep);

    /// <summary>Builds a vertical scroll view with an explicit distance per wheel step.</summary>
    public BlendScrollHandle Create(
        EntMut parent,
        out EntMut viewport,
        out EntMut content,
        float wheelStep)
    {
        BlendScrollHandle handle = new();
        EntMut lastFocused = default;

        Node(parent, out var viewportNode);
        Node(viewportNode, out var contentNode);

        viewportNode
            .Mutate()
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.None)
            .InnerScrollOffsetF(() =>
                (0, -MathF.Round(handle.Offset)))
            .IsScrollableV(true)
            .OnScrollF(wheel =>
            {
                handle.Offset = Math.Clamp(
                    handle.Offset - wheel.Y * wheelStep,
                    0,
                    Maximum());
            })
            .OnUpdateF(() =>
            {
                var focused = FindFocusedDescendant(contentNode);

                if (focused != lastFocused)
                {
                    lastFocused = focused;

                    if (focused != default && Maximum() > 0)
                    {
                        var relTop = focused.PositionR.Y - viewportNode.PositionR.Y;
                        var relBot = relTop + focused.SizeR.Y;
                        handle.EnsureVisible(handle.Offset + relTop, handle.Offset + relBot, viewportNode.SizeR.Y);
                    }
                }

                handle.Offset = Math.Clamp(
                    handle.Offset,
                    0,
                    Maximum());
            });
        {
            contentNode
                .Mutate()
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1, 0))
                .SizeInnerSumRelativeV((0, 1))
                .InnerLayoutV(InnerLayout.VerticalList);

            Node(viewportNode, out var track)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Right)
                .SizeRelativeV((0, 1))
                .SizeV((ScrollbarWidth, 0))
                .ColorF(() => s.Palette.AppBackground)
                .IsDisabledF(() => Maximum() <= 0);
            {
                Node(track)
                    .IsFloatingV(true)
                    .AlignmentV(Alignment.Top)
                    .SizeRelativeV((1, 0))
                    .SizeF(() => (0, ThumbHeight()))
                    .OffsetF(() => (0, ThumbOffset()))
                    .ColorF(() => s.Palette.Accent);
            }
        }

        viewport = viewportNode;
        content = contentNode;
        return handle;

        float Maximum() =>
            MathF.Max(
                0,
                contentNode.SizeR.Y
                - viewportNode.SizeR.Y);

        float ThumbHeight()
        {
            if (contentNode.SizeR.Y <= 0)
                return viewportNode.SizeR.Y;

            return Math.Clamp(
                viewportNode.SizeR.Y
                * viewportNode.SizeR.Y
                / contentNode.SizeR.Y,
                MinimumThumbHeight,
                viewportNode.SizeR.Y);
        }

        float ThumbOffset()
        {
            var maximum = Maximum();
            if (maximum <= 0)
                return 0;

            return handle.Offset
                   / maximum
                   * MathF.Max(
                       0,
                       viewportNode.SizeR.Y
                       - ThumbHeight());
        }
    }

    private static EntMut FindFocusedDescendant(EntMut node)
    {
        if (node.IsFocusedR)
            return node;

        foreach (var child in node.NodesR.Span)
        {
            var focused = FindFocusedDescendant(child);

            if (focused != default)
                return focused;
        }

        return default;
    }
}
