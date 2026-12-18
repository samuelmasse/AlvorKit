namespace AlvorKit;

/// <summary>Zero-allocation text formatter and vector graph painter for the prebuilt engine performance overlay.</summary>
[Root]
public class PerfOverlayPresenter(
    RootSprites sprites,
    RootText text,
    RootScreen screen,
    RootPerf perf,
    RootInputActions actions,
    RootInputPrompts prompts,
    PerfOverlayOptions options)
{
    private const int SparklineSamples = 60;

    private HotkeyCache hotkeyCache = new() { Revision = -1 };

    /// <summary>Formats the micro-pill FPS and frame duration readout.</summary>
    public ReadOnlySpan<char> MicroText()
    {
        var s = perf.Summary;
        return text.Format("{0:0} FPS  {1:0.0}ms", s.Fps, s.InstantMs);
    }

    /// <summary>Returns the optional game-contributed micro-pill badge span.</summary>
    public ReadOnlySpan<char> MicroBadgeText() => perf.Rows.Badge;

    /// <summary>Formats the compact header line showing FPS, frame duration, and physical viewport size.</summary>
    public ReadOnlySpan<char> HeaderText()
    {
        var s = perf.Summary;
        return text.Format("FPS {0:0.0} ({1:0.00}ms) {2}x{3}", s.Fps, s.InstantMs, s.Viewport.X, s.Viewport.Y);
    }

    /// <summary>Returns the FPS health color for header and micro-pill readouts.</summary>
    public Vec4 FpsColor() => perf.Summary.Fps switch
    {
        >= 115f => new(0.24f, 0.96f, 0.64f, 1f),
        >= 55f => new(0.32f, 0.96f, 0.56f, 1f),
        >= 30f => new(1.00f, 0.82f, 0.26f, 1f),
        _ => new(1.00f, 0.34f, 0.26f, 1f),
    };

    /// <summary>Formats the live bound hotkey, presentation sync mode, and optional FPS cap badge.</summary>
    public ReadOnlySpan<char> SyncBadgeText()
    {
        var cap = screen.MaxFps;
        var mode = screen.VSyncMode;
        var label = ResolveHotkeyLabel();
        var hasKey = label.Length > 0;

        if (mode == VSyncMode.Off)
        {
            if (cap > 0)
                return hasKey ? text.Format("{0}  {1} FPS", label, cap) : text.Format("{0} FPS", cap);

            return hasKey ? text.Format("{0}  UNCAP", label) : "UNCAP";
        }

        if (cap > 0)
            return hasKey ? text.Format("{0}  VSYNC {1}", label, cap) : text.Format("VSYNC {0}", cap);

        return hasKey ? text.Format("{0}  VSYNC", label) : "VSYNC";
    }

    /// <summary>Formats the top-left graph scale caption.</summary>
    public ReadOnlySpan<char> GraphCaptionText()
    {
        var ceil = perf.Summary.GraphCeilingMs > 0f ? perf.Summary.GraphCeilingMs : 50f;
        return text.Format("{0:0.0}ms  |  Frame  CPU  GC", ceil);
    }

    /// <summary>Formats the top-right reference line legend matching the active graph ceiling.</summary>
    public ReadOnlySpan<char> GraphTargetText()
    {
        var ceil = perf.Summary.GraphCeilingMs > 0f ? perf.Summary.GraphCeilingMs : 50f;
        return ceil <= 18f ? "8.3 / 16.7ms" : "16.7 / 33.3ms";
    }

    /// <summary>Formats average FPS and 1% low frame timings.</summary>
    public ReadOnlySpan<char> FrameRow()
    {
        var s = perf.Summary;
        return text.Format("Frame  avg {0:0.0} ({1:0.00}ms)  1% {2:0.0} ({3:0.0}ms)", s.AvgFps, s.AvgMs, s.OnePercentLowFps, s.OnePercentLowMs);
    }

    /// <summary>Formats minimum, maximum, and jitter (<c>p95 - p50</c>) frame-time statistics.</summary>
    public ReadOnlySpan<char> RangeRow()
    {
        var s = perf.Summary;
        return text.Format("Range  min {0:0.00}ms  max {1:0.00}ms  jit {2:0.00}ms", s.MinMs, s.MaxMs, s.JitterMs);
    }

    /// <summary>Formats smoothed CPU total, update, and render timings.</summary>
    public ReadOnlySpan<char> CpuRow()
    {
        var s = perf.Summary;
        return text.Format("CPU    tot {0:0.00}ms  upd {1:0.00}ms  rnd {2:0.00}ms", s.CpuMs, s.UpdateMs, s.RenderMs);
    }

    /// <summary>Formats per-frame allocation rate, GC collection counts, and managed heap size.</summary>
    public ReadOnlySpan<char> MemoryRow()
    {
        var s = perf.Summary;

        if (s.AvgAllocBytes >= 1024f)
            return text.Format("Mem    {0:0.0}KB/f  GC {1}/{2}/{3}  {4:0.0}MB", s.AvgAllocBytes / 1024f, s.Gen0, s.Gen1, s.Gen2, s.HeapMb);

        return text.Format("Mem    {0:0}B/f  GC {1}/{2}/{3}  {4:0.0}MB", s.AvgAllocBytes, s.Gen0, s.Gen1, s.Gen2, s.HeapMb);
    }

    /// <summary>Returns the color for the memory/allocation row, highlighting unexpected per-frame allocations.</summary>
    public Vec4 MemoryColor() => perf.Summary.AvgAllocBytes switch
    {
        >= 65536f => new(1.00f, 0.36f, 0.30f, 0.96f),
        >= 4096f => new(1.00f, 0.80f, 0.26f, 0.96f),
        _ => options.Theme.SecondaryText,
    };

    /// <summary>Returns custom game telemetry row <paramref name="index"/> from <see cref="RootPerf.Rows"/>.</summary>
    public ReadOnlySpan<char> GameRow(int index) => perf.Rows.GetRow(index);

    /// <summary>Returns custom game telemetry row tooltip <paramref name="index"/> from <see cref="RootPerf.Rows"/>.</summary>
    public ReadOnlySpan<char> GameRowTooltip(int index) => perf.Rows.GetTooltip(index);

    /// <summary>Draws a crisp 1-logical-unit border around <paramref name="node"/>.</summary>
    public void DrawPanelBorder(EntMut node) => DrawBorder(node, options.Theme.PanelBorder);

    /// <summary>Draws a crisp 1-logical-unit border around <paramref name="node"/> in <paramref name="color"/>.</summary>
    public void DrawBoxBorder(EntMut node, Vec4 color) => DrawBorder(node, color);

    /// <summary>Draws the 60-sample mini sparkline inside the micro FPS pill.</summary>
    public void DrawSparkline(EntMut graph)
    {
        DrawBorder(graph, options.Theme.GraphBorder);
        var origin = graph.PositionR;
        var size = graph.SizeR;

        if (size.X <= 4f || size.Y <= 4f)
            return;

        var left = origin.X + 1f;
        var bottom = origin.Y + size.Y - 1f;
        var width = size.X - 2f;
        var height = size.Y - 2f;
        var count = Math.Min(perf.SampleCount, SparklineSamples);
        var head = perf.HeadIndex;
        var frames = perf.FrameHistory;
        var ceil = MathF.Max(1f, perf.Summary.GraphCeilingMs);
        var step = width / SparklineSamples;
        var barW = MathF.Max(1f, step - 0.25f);
        var offset = SparklineSamples - count;

        for (var i = 0; i < count; i++)
        {
            var ringIdx = (head - count + i + RootPerf.HistoryLength) % RootPerf.HistoryLength;
            var ms = frames[ringIdx];
            var bh = Math.Clamp(ms / ceil, 0.08f, 1f) * height;
            sprites.Batch.Draw((left + (offset + i) * step, bottom - bh), (barW, bh), BarColor(ms));
        }
    }

    /// <summary>Draws the 180-sample frame-time, CPU overlay, GC hitch ticks, and auto-scaled reference lines.</summary>
    public void DrawFrameGraph(EntMut graph)
    {
        DrawBorder(graph, options.Theme.GraphBorder);
        var origin = graph.PositionR;
        var size = graph.SizeR;

        if (size.X <= 4f || size.Y <= 4f)
            return;

        var pad = 1.5f;
        var left = origin.X + pad;
        var top = origin.Y + pad;
        var width = size.X - pad * 2f;
        var height = size.Y - pad * 2f;
        var bottom = top + height;
        var count = perf.SampleCount;
        var head = perf.HeadIndex;
        var frames = perf.FrameHistory;
        var cpus = perf.CpuHistory;
        var gcs = perf.GcHistory;
        var ceil = MathF.Max(1f, perf.Summary.GraphCeilingMs);
        var step = width / RootPerf.HistoryLength;
        var barW = MathF.Max(1f, step - 0.3f);
        var start = RootPerf.HistoryLength - count;

        for (var i = 0; i < count; i++)
        {
            var ringIdx = (head - count + i + RootPerf.HistoryLength) % RootPerf.HistoryLength;
            var frameMs = frames[ringIdx];
            var cpuMs = cpus[ringIdx];
            var x = left + (start + i) * step;

            var fh = Math.Clamp(frameMs / ceil, 0.02f, 1f) * height;
            sprites.Batch.Draw((x, bottom - fh), (barW, fh), BarColor(frameMs));

            var ch = Math.Clamp(cpuMs / ceil, 0.01f, 1f) * height;
            sprites.Batch.Draw((x, bottom - ch), (barW, ch), options.Theme.CpuText with { W = 0.88f });

            var gc = gcs[ringIdx];

            if (gc != 0)
            {
                var gcColor = (gc & RootPerf.GcFlagGen2) != 0
                    ? new Vec4(1.00f, 0.24f, 0.36f, 0.96f)
                    : ((gc & RootPerf.GcFlagGen1) != 0 ? new Vec4(1.00f, 0.62f, 0.18f, 0.94f) : new Vec4(0.96f, 0.42f, 0.78f, 0.88f));
                sprites.Batch.Draw((x, top), (MathF.Max(1.5f, barW), 4f), gcColor);
            }
        }

        DrawReferenceLine(left, width, bottom, height, ceil, 16.67f, new(0.26f, 0.95f, 0.50f, 0.46f));
        DrawReferenceLine(left, width, bottom, height, ceil, 33.33f, new(1.00f, 0.72f, 0.22f, 0.46f));

        if (ceil <= 18f)
            DrawReferenceLine(left, width, bottom, height, ceil, 8.33f, new(0.34f, 0.82f, 1.00f, 0.42f));
    }

    private void DrawReferenceLine(float left, float width, float bottom, float height, float ceil, float targetMs, Vec4 color)
    {
        if (targetMs >= ceil * 0.96f)
            return;

        var y = bottom - (targetMs / ceil) * height;
        sprites.Batch.Draw((left, y), (width, 1f), color);
    }

    private void DrawBorder(EntMut node, Vec4 color)
    {
        var p = node.PositionR;
        var s = node.SizeR;
        var t = 1f;
        sprites.Batch.Draw((p.X, p.Y), (s.X, t), color);
        sprites.Batch.Draw((p.X, p.Y + s.Y - t), (s.X, t), color);
        sprites.Batch.Draw((p.X, p.Y), (t, s.Y), color);
        sprites.Batch.Draw((p.X + s.X - t, p.Y), (t, s.Y), color);
    }

    private static Vec4 BarColor(float frameMs) => frameMs switch
    {
        <= 18.5f => new(0.22f, 0.84f, 0.46f, 0.78f),
        <= 34.5f => new(0.98f, 0.74f, 0.20f, 0.84f),
        _ => new(1.00f, 0.28f, 0.22f, 0.90f),
    };

    private string ResolveHotkeyLabel()
    {
        var rev = actions.Revision;
        var device = actions.Devices.ActiveDevice;
        var glyph = actions.Devices.ResolveGlyphStyle(actions.Settings.Gamepad.GlyphPreference);

        if (hotkeyCache.Revision != rev || hotkeyCache.Device != device || hotkeyCache.Glyph != glyph)
        {
            hotkeyCache.Revision = rev;
            hotkeyCache.Device = device;
            hotkeyCache.Glyph = glyph;
            hotkeyCache.Label = prompts.FormatPrimary(PerfOverlayOptions.ActionId);
        }

        return hotkeyCache.Label ?? string.Empty;
    }

    private struct HotkeyCache
    {
        public long Revision;
        public InputDeviceKind Device;
        public GamepadGlyphStyle Glyph;
        public string? Label;
    }
}
