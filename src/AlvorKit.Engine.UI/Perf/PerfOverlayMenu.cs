namespace AlvorKit;

/// <summary>Declarative AlvorKit.UI overlay tree rendering Micro Pill and Compact HUD performance modes.</summary>
[Root]
public class PerfOverlayMenu(
    RootRoboto roboto,
    RootPerf perf,
    PerfOverlayOptions options,
    PerfOverlayPresenter presenter,
    PerfOverlayWindowControls windowControls)
{
    private const float CompactWidth = 348f;
    private const float CompactBaseHeight = 176f;
    private const float GameRowPitch = 15f;
    private const int VisibleGameRows = 4;

    /// <summary>Mounts the toggleable micro and compact performance overlay nodes onto <paramref name="root"/>.</summary>
    public void Create(EntMut root)
    {
        var theme = options.Theme;
        var (alignment, offset) = ResolveAnchor(options.Corner, options.Margin);

        void TextStyle(EntMut node) => node.Mutate()
            .FontV(roboto.Font)
            .FontSizeV(10)
            .TextAlignmentV(Alignment.Left | Alignment.Top)
            .SizeRelativeV(Vec2.Zero);

        Node(root, out var overlay)
            .SizeRelativeV(Vec2.One);
        {
            MountMicroPill(overlay, alignment, offset, theme, TextStyle);
            MountCompactHud(overlay, alignment, offset, theme, TextStyle);
        }
    }

    private void MountMicroPill(
        EntMut parent,
        Alignment alignment,
        Vec2 offset,
        PerfOverlayTheme theme,
        Action<EntMut> textStyle)
    {
        Node(parent, out var pill)
            .IsDisabledF(() => perf.Mode != PerfOverlayMode.Micro)
            .IsInputDisabledV(true)
            .AlignmentV(alignment)
            .OffsetV(offset)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => perf.Rows.Badge.IsEmpty ? new Vec2(204f, 28f) : new Vec2(304f, 28f))
            .ColorV(theme.PanelBackground)
            .OnDrawF(() => presenter.DrawPanelBorder(pill));
        {
            Node(pill)
                .Mutate(textStyle)
                .FontSizeV(11)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .OffsetV((9f, 0f))
                .SizeV((116f, 16f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextF(presenter.MicroText)
                .TextColorF(presenter.FpsColor);

            Node(pill, out var spark)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .OffsetV((128f, 0f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((68f, 18f))
                .ColorV(theme.GraphBackground)
                .OnDrawF(() => presenter.DrawSparkline(spark));

            Node(pill)
                .IsDisabledF(() => perf.Rows.Badge.IsEmpty)
                .Mutate(textStyle)
                .FontSizeV(10)
                .AlignmentV(Alignment.Right | Alignment.Vertical)
                .OffsetV((-9f, 0f))
                .SizeV((94f, 15f))
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextF(presenter.MicroBadgeText)
                .TextColorV(theme.GameText);
        }
    }

    private void MountCompactHud(
        EntMut parent,
        Alignment alignment,
        Vec2 offset,
        PerfOverlayTheme theme,
        Action<EntMut> textStyle)
    {
        float TelemetryHeight()
        {
            var extra = Math.Min(perf.Rows.RowCount, VisibleGameRows);
            return extra > 0 ? CompactBaseHeight + 9f + extra * GameRowPitch : CompactBaseHeight;
        }

        Node(parent, out var panel)
            .IsDisabledF(() => perf.Mode != PerfOverlayMode.Compact)
            .IsSelectableV(options.ShowWindowControls)
            .OnPressF(windowControls.CancelEdit)
            .AlignmentV(alignment)
            .OffsetV(offset)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => new Vec2(
                CompactWidth,
                TelemetryHeight() + (options.ShowWindowControls ? PerfOverlayWindowControls.SectionHeight : 0f)))
            .ColorV(theme.PanelBackground)
            .OnDrawF(() => presenter.DrawPanelBorder(panel));
        {
            Node(panel)
                .Mutate(textStyle)
                .FontSizeV(11)
                .AlignmentV(Alignment.Left | Alignment.Top)
                .OffsetV((9f, 7f))
                .SizeV((248f, 16f))
                .TextF(presenter.HeaderText)
                .TextColorF(presenter.FpsColor)
                .TooltipV("Recent FPS & Viewport\n12-frame average frame rate and frame time.\nResolution is the physical swapchain pixel size.");

            Node(panel)
                .Mutate(textStyle)
                .FontSizeV(10)
                .TextAlignmentV(Alignment.Right | Alignment.Top)
                .AlignmentV(Alignment.Right | Alignment.Top)
                .OffsetV((-9f, 8f))
                .SizeV((84f, 15f))
                .TextF(presenter.SyncBadgeText)
                .TextColorV(theme.SecondaryText)
                .TooltipV("Overlay Mode & Sync State\nPress the hotkey to cycle Off -> Micro -> Compact.\nShows active VSync mode and foreground FPS cap.");

            Node(panel, out var graph)
                .AlignmentV(Alignment.Left | Alignment.Top)
                .OffsetV((9f, 27f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((CompactWidth - 18f, 74f))
                .ColorV(theme.GraphBackground)
                .OnDrawF(() => presenter.DrawFrameGraph(graph))
                .TooltipV(
                    "Frame-Time History (180 frames)\n" +
                    "Bars: green <= 18.5ms, amber <= 34.5ms, red > 34.5ms.\n" +
                    "Cyan overlay: CPU work (update + render).\n" +
                    "Top ticks: .NET GC (pink Gen0, orange Gen1, red Gen2).\n" +
                    "Lines: 8.3 / 16.7 / 33.3ms frame-time budgets.");

            Node(panel)
                .Mutate(textStyle)
                .FontSizeV(9)
                .AlignmentV(Alignment.Left | Alignment.Top)
                .OffsetV((13f, 29f))
                .SizeV((230f, 13f))
                .TextF(presenter.GraphCaptionText)
                .TextColorV(theme.SecondaryText);

            Node(panel)
                .Mutate(textStyle)
                .FontSizeV(9)
                .TextAlignmentV(Alignment.Right | Alignment.Top)
                .AlignmentV(Alignment.Right | Alignment.Top)
                .OffsetV((-13f, 29f))
                .SizeV((92f, 13f))
                .TextF(presenter.GraphTargetText)
                .TextColorV(new(0.32f, 0.96f, 0.56f, 0.85f));

            MountStatRow(panel, textStyle, 107f, presenter.FrameRow, theme.PrimaryText,
                "Rolling Frame Timing (180 frames)\navg: mean FPS and frame duration.\n1%: 99th-percentile worst frame time (1% low FPS).");
            MountStatRow(panel, textStyle, 123f, presenter.RangeRow, theme.SecondaryText,
                "Frame-Time Spread (180 frames)\nmin / max: fastest and slowest frames in window.\njit: frame-time jitter (p95 minus p50).");
            MountStatRow(panel, textStyle, 139f, presenter.CpuRow, theme.CpuText,
                "Smoothed CPU Work Per Frame\ntot: combined CPU frame time.\nupd: simulation and input update.\nrnd: render submission work.");

            Node(panel)
                .Mutate(textStyle)
                .AlignmentV(Alignment.Left | Alignment.Top)
                .OffsetV((9f, 155f))
                .SizeV((CompactWidth - 18f, 15f))
                .TextF(presenter.MemoryRow)
                .TextColorF(presenter.MemoryColor)
                .TooltipV(
                    "Managed Memory & Garbage Collection\n" +
                    "KB/f: mean managed allocations per frame.\n" +
                    "GC: cumulative Gen0 / Gen1 / Gen2 collections.\n" +
                    "MB: current managed heap size.");

            Node(panel)
                .IsDisabledF(() => perf.Rows.RowCount == 0)
                .AlignmentV(Alignment.Left | Alignment.Top)
                .OffsetV((9f, 173f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((CompactWidth - 18f, 1f))
                .ColorV(theme.Divider);

            for (var i = 0; i < VisibleGameRows; i++)
            {
                var idx = i;
                Node(panel)
                    .IsDisabledF(() => idx >= perf.Rows.RowCount)
                    .Mutate(textStyle)
                    .AlignmentV(Alignment.Left | Alignment.Top)
                    .OffsetV((9f, 179f + idx * GameRowPitch))
                    .SizeV((CompactWidth - 18f, 15f))
                    .TextF(() => presenter.GameRow(idx))
                    .TooltipF(() => presenter.GameRowTooltip(idx))
                    .TextColorV(theme.GameText);
            }

            if (options.ShowWindowControls)
                windowControls.Mount(panel, TelemetryHeight);
        }
    }

    private static void MountStatRow(
        EntMut panel,
        Action<EntMut> textStyle,
        float y,
        Func<ReadOnlySpan<char>> textGetter,
        Vec4 color,
        string tooltip)
    {
        Node(panel)
            .Mutate(textStyle)
            .AlignmentV(Alignment.Left | Alignment.Top)
            .OffsetV((9f, y))
            .SizeV((CompactWidth - 18f, 15f))
            .TextF(textGetter)
            .TextColorV(color)
            .TooltipV(tooltip);
    }

    private static (Alignment Alignment, Vec2 Offset) ResolveAnchor(PerfOverlayCorner corner, Vec2 margin) => corner switch
    {
        PerfOverlayCorner.TopLeft => (Alignment.Left | Alignment.Top, new(margin.X, margin.Y)),
        PerfOverlayCorner.BottomRight => (Alignment.Right | Alignment.Bottom, new(-margin.X, -margin.Y)),
        PerfOverlayCorner.BottomLeft => (Alignment.Left | Alignment.Bottom, new(margin.X, -margin.Y)),
        _ => (Alignment.Right | Alignment.Top, new(-margin.X, margin.Y)),
    };
}
