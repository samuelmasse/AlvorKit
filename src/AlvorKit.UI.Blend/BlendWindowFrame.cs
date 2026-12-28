namespace AlvorKit;

/// <summary>Builds floating draggable, 8-edge resizable windows with z-order focus, open/close, and pin support.</summary>
public class BlendWindowFrame(BlendStyle s, UiMouse uiMouse)
{
    private const float EdgeGrip = 5f;
    private const float CornerGrip = 9f;

    /// <summary>Mounts a floating window onto <paramref name="windowsLayer"/> and returns its handle.</summary>
    public BlendWindowHandle Create(
        EntMut windowsLayer,
        BlendWindowOptions options,
        out EntMut window,
        out EntMut body)
    {
        if (!windowsLayer.IsOrderedFV.Resolve())
            windowsLayer.IsOrderedFV = true;

        Node(windowsLayer, out var windowNode);
        Node(windowNode, out var headerNode);
        Node(windowNode, out var bodyNode);

        var handle = new BlendWindowHandle(windowNode, headerNode, bodyNode, options);
        var clampToParent = (options.Flags & BlendWindowFlags.ClampToParent) != 0;
        var draggable = (options.Flags & BlendWindowFlags.Draggable) != 0;
        var dragOriginMouse = Vec2.Zero;
        var dragOriginPos = Vec2.Zero;
        EntMut lastPressed = default;

        windowNode
            .Mutate()
            .SizeRelativeV((0, 0))
            .SizeF(() => handle.Size)
            .OffsetF(() => handle.Position)
            .OrderValueF(() => handle.Order)
            .IsDisabledF(() => !handle.IsOpen)
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .ColorV(s.Palette.Panel)
            .IsSelectableV(true)
            .OnPressF(handle.Focus)
            .OnUpdateF(() =>
            {
                var pressed = uiMouse.Pressed;

                if (pressed != lastPressed)
                {
                    lastPressed = pressed;

                    if (pressed != default && NodeIsDescendantOf(pressed, windowNode))
                        handle.Focus();
                }
            })
            .Mutate(s.StrongBorder);
        {
            headerNode
                .Mutate()
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1, 0))
                .SizeV((0, s.Metrics.PanelTitleHeight))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .ColorV(s.Palette.Raised)
                .IsSelectableV(true)
                .CursorV(draggable ? CursorShape.Move : CursorShape.Default)
                .OnPressF(() =>
                {
                    handle.Focus();
                    dragOriginMouse = uiMouse.Position;
                    dragOriginPos = handle.Position;
                })
                .OnUpdateF(() =>
                {
                    if (!draggable || !headerNode.IsPressedR)
                        return;

                    var next = dragOriginPos + (uiMouse.Position - dragOriginMouse);

                    if (clampToParent && windowsLayer.SizeR.X > 0f && windowsLayer.SizeR.Y > 0f)
                        next = ClampPosition(next, handle.Size, windowsLayer.SizeR);

                    handle.Move(next);
                })
                .Mutate(s.BottomRule);
            {
                Node(headerNode)
                    .Mutate(s.EmphasisCellLabel)
                    .SizeWeightV(1f)
                    .TextPaddingV((s.Metrics.LooseSpacing, 0, s.Metrics.CompactSpacing, 0))
                    .TextV(options.Title);

                if ((options.Flags & BlendWindowFlags.Pinnable) != 0)
                {
                    Node(headerNode)
                        .Mutate(s.SquareButton)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .AlignmentV(Alignment.Vertical)
                        .MarginV((0, 0, 2, 0))
                        .ColorF(() => handle.IsPinned ? s.Palette.Accent : s.Palette.Raised)
                        .TextF(() => handle.IsPinned ? "P" : "p")
                        .OnClickF(() =>
                        {
                            handle.Focus();
                            handle.IsPinned = !handle.IsPinned;
                        });
                }

                if ((options.Flags & BlendWindowFlags.Closable) != 0)
                {
                    Node(headerNode)
                        .Mutate(s.SquareButton)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .AlignmentV(Alignment.Vertical)
                        .MarginV((0, 0, 2, 0))
                        .TextV("X")
                        .OnClickF(handle.Close);
                }
            }

            bodyNode
                .Mutate()
                .SizeRelativeV((1, 0))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .IsSelectableV(true)
                .OnPressF(handle.Focus);

            MountResizeHandles(windowNode, handle, options.ResizeEdges);
        }

        window = windowNode;
        body = bodyNode;
        return handle;
    }

    private void MountResizeHandles(EntMut window, BlendWindowHandle handle, BlendWindowResizeEdges edges)
    {
        if (edges == BlendWindowResizeEdges.None)
            return;

        if ((edges & BlendWindowResizeEdges.Left) != 0)
            AddGrip(window, handle, BlendWindowResizeEdges.Left, Alignment.Left, (0, 1), (EdgeGrip, 0), CursorShape.ResizeHorizontal);

        if ((edges & BlendWindowResizeEdges.Right) != 0)
            AddGrip(window, handle, BlendWindowResizeEdges.Right, Alignment.Right, (0, 1), (EdgeGrip, 0), CursorShape.ResizeHorizontal);

        if ((edges & BlendWindowResizeEdges.Top) != 0)
            AddGrip(window, handle, BlendWindowResizeEdges.Top, Alignment.Top, (1, 0), (0, EdgeGrip), CursorShape.ResizeVertical);

        if ((edges & BlendWindowResizeEdges.Bottom) != 0)
            AddGrip(window, handle, BlendWindowResizeEdges.Bottom, Alignment.Bottom, (1, 0), (0, EdgeGrip), CursorShape.ResizeVertical);

        var tl = BlendWindowResizeEdges.Left | BlendWindowResizeEdges.Top;
        var tr = BlendWindowResizeEdges.Right | BlendWindowResizeEdges.Top;
        var bl = BlendWindowResizeEdges.Left | BlendWindowResizeEdges.Bottom;
        var br = BlendWindowResizeEdges.Right | BlendWindowResizeEdges.Bottom;

        if ((edges & tl) == tl)
            AddGrip(window, handle, tl, Alignment.Left | Alignment.Top, (0, 0), (CornerGrip, CornerGrip), CursorShape.ResizeDiagonalDown);

        if ((edges & tr) == tr)
            AddGrip(window, handle, tr, Alignment.Right | Alignment.Top, (0, 0), (CornerGrip, CornerGrip), CursorShape.ResizeDiagonalUp);

        if ((edges & bl) == bl)
            AddGrip(window, handle, bl, Alignment.Left | Alignment.Bottom, (0, 0), (CornerGrip, CornerGrip), CursorShape.ResizeDiagonalUp);

        if ((edges & br) == br)
        {
            AddGrip(window, handle, br, Alignment.Right | Alignment.Bottom, (0, 0),
                (CornerGrip, CornerGrip), CursorShape.ResizeDiagonalDown);
        }
    }

    private void AddGrip(
        EntMut window,
        BlendWindowHandle handle,
        BlendWindowResizeEdges mask,
        Alignment alignment,
        Vec2 relativeSize,
        Vec2 size,
        CursorShape cursor)
    {
        var startMouse = Vec2.Zero;
        var startPos = Vec2.Zero;
        var startSize = Vec2.Zero;

        Node(window, out var grip)
            .IsFloatingV(true)
            .IsPostSizedV(true)
            .AlignmentV(alignment)
            .SizeRelativeV(relativeSize)
            .SizeV(size)
            .IsSelectableV(true)
            .CursorV(cursor)
            .OnPressF(() =>
            {
                handle.Focus();
                startMouse = uiMouse.Position;
                startPos = handle.Position;
                startSize = handle.Size;
            })
            .OnUpdateF(() =>
            {
                if (!grip.IsPressedR)
                    return;

                var delta = uiMouse.Position - startMouse;
                var nextPos = startPos;
                var nextSize = startSize;

                if ((mask & BlendWindowResizeEdges.Right) != 0)
                    nextSize.X = startSize.X + delta.X;

                if ((mask & BlendWindowResizeEdges.Bottom) != 0)
                    nextSize.Y = startSize.Y + delta.Y;

                if ((mask & BlendWindowResizeEdges.Left) != 0)
                {
                    var clampedW = handle.ClampSize((startSize.X - delta.X, nextSize.Y)).X;
                    nextPos.X = startPos.X + (startSize.X - clampedW);
                    nextSize.X = clampedW;
                }

                if ((mask & BlendWindowResizeEdges.Top) != 0)
                {
                    var clampedH = handle.ClampSize((nextSize.X, startSize.Y - delta.Y)).Y;
                    nextPos.Y = startPos.Y + (startSize.Y - clampedH);
                    nextSize.Y = clampedH;
                }

                handle.SetBounds(nextPos, nextSize);
            });
    }

    private static Vec2 ClampPosition(Vec2 pos, Vec2 size, Vec2 container) => new(
        Math.Clamp(pos.X, 0f, MathF.Max(0f, container.X - size.X)),
        Math.Clamp(pos.Y, 0f, MathF.Max(0f, container.Y - size.Y)));
}
