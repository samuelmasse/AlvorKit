namespace AlvorKit;

/// <summary>Built-in mouse-following tooltip layer mounted on the engine's top-most tooltip surface.</summary>
[Root]
public class UiTooltipMenu(RootUi ui, RootSprites sprites, UiTooltipHost host)
{
    private const float OffsetX = 14f;
    private const float OffsetY = 18f;
    private const float ShadowOffsetX = 3f;
    private const float ShadowOffsetY = 4f;
    private const float EdgeInset = 8f;
    private const int MaxBodyLines = 6;

    /// <summary>Mounts the default zero-allocation tooltip node tree under <paramref name="root"/> for <paramref name="surface"/>.</summary>
    public void Mount(EntMut root, UiSurface surface)
    {
        root.Mutate().IsInputDisabledV(true);

        EntMut tooltip = default;
        Node(root, out var layer)
            .SizeRelativeV((1, 1))
            .IsDisabledF(() => !ui.Tooltip.IsVisible || ui.Tooltip.Text.IsEmpty)
            .OnDrawF(() => DrawShadow(tooltip));
        {
            Node(layer, out tooltip)
                .InnerLayoutV(InnerLayout.VerticalList)
                .SizeRelativeV((0, 0))
                .SizeInnerSumRelativeV((0, 1))
                .SizeInnerMaxRelativeV((1, 0))
                .InnerSpacingF(() => host.ResolveTheme(ui.Tooltip).LineSpacing)
                .PaddingF(() => host.ResolveTheme(ui.Tooltip).Padding)
                .ColorF(() => host.ResolveTheme(ui.Tooltip).Background)
                .OffsetF(() => ResolveOffset(surface, layer, tooltip))
                .OnDrawF(() =>
                {
                    if (host.FrameDrawer == null || !host.FrameDrawer(tooltip, ui.Tooltip))
                        DrawBorder(tooltip);
                });
            {
                Node(tooltip, out var titleRow)
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .SizeRelativeV((0, 0))
                    .SizeInnerSumRelativeV((1, 0))
                    .SizeInnerMaxRelativeV((0, 1))
                    .InnerSpacingV(6f);
                {
                    Node(titleRow)
                        .SizeRelativeV((0, 0))
                        .SizeF(() => host.ResolveTheme(ui.Tooltip).SwatchSize)
                        .AlignmentV(Alignment.Vertical)
                        .ColorF(() => ui.Tooltip.Color)
                        .IsDisabledF(() => ui.Tooltip.Color.W <= 0f);

                    Node(titleRow)
                        .FontF(() => host.ResolveTheme(ui.Tooltip).TitleFont)
                        .FontSizeF(() => host.ResolveTheme(ui.Tooltip).TitleFontSize)
                        .TextColorF(() => host.ResolveTheme(ui.Tooltip).TitleColor)
                        .TextShadowOffsetF(() => host.ResolveTheme(ui.Tooltip).TitleShadowOffset)
                        .TextShadowColorF(() => host.ResolveTheme(ui.Tooltip).TitleShadowColor)
                        .SizeRelativeV((0, 0))
                        .SizeTextRelativeV((1, 1))
                        .TextF(() => UiTooltip.SliceLine(ui.Tooltip.Text, 0));
                }

                for (var i = 1; i <= MaxBodyLines; i++)
                {
                    var lineIndex = i;
                    Node(tooltip)
                        .FontF(() => host.ResolveTheme(ui.Tooltip).BodyFont)
                        .FontSizeF(() => host.ResolveTheme(ui.Tooltip).BodyFontSize)
                        .TextColorF(() => host.ResolveTheme(ui.Tooltip).BodyColor)
                        .SizeRelativeV((0, 0))
                        .SizeTextRelativeV((1, 1))
                        .TextF(() => UiTooltip.SliceLine(ui.Tooltip.Text, lineIndex))
                        .IsDisabledF(() => UiTooltip.SliceLine(ui.Tooltip.Text, lineIndex).IsEmpty);
                }
            }
        }
    }

    private Vec2 ResolveOffset(UiSurface surface, EntMut layer, EntMut tooltip)
    {
        var pointer = (ui.Tooltip.ClientPosition - surface.CurrentViewport.Min) / MathF.Max(0.01f, surface.CurrentScale);
        var size = tooltip.SizeR;
        var bounds = layer.SizeR;

        var x = pointer.X + OffsetX;

        if (x + size.X > bounds.X - EdgeInset)
            x = pointer.X - OffsetX - size.X;

        x = Math.Clamp(x, EdgeInset, MathF.Max(EdgeInset, bounds.X - EdgeInset - size.X));

        var y = pointer.Y + OffsetY;

        if (y + size.Y > bounds.Y - EdgeInset)
            y = pointer.Y - OffsetY - size.Y;

        y = Math.Clamp(y, EdgeInset, MathF.Max(EdgeInset, bounds.Y - EdgeInset - size.Y));

        return (MathF.Floor(x), MathF.Floor(y));
    }

    private void DrawShadow(EntMut tooltip)
    {
        var shadow = host.ResolveTheme(ui.Tooltip).Shadow;

        if (shadow.W <= 0f || tooltip == default || tooltip.SizeR == default)
            return;

        sprites.Batch.Draw(tooltip.PositionR + new Vec2(ShadowOffsetX, ShadowOffsetY), tooltip.SizeR, shadow);
    }

    private void DrawBorder(EntMut tooltip)
    {
        var border = host.ResolveTheme(ui.Tooltip).Border;

        if (border.W <= 0f || tooltip.SizeR == default)
            return;

        var p = tooltip.PositionR;
        var s = tooltip.SizeR;
        sprites.Batch.Draw((p.X, p.Y), (s.X, 1f), border);
        sprites.Batch.Draw((p.X, p.Y + s.Y - 1f), (s.X, 1f), border);
        sprites.Batch.Draw((p.X, p.Y), (1f, s.Y), border);
        sprites.Batch.Draw((p.X + s.X - 1f, p.Y), (1f, s.Y), border);
    }
}
