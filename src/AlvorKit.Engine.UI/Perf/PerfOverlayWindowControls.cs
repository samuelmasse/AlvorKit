namespace AlvorKit;

/// <summary>Interactive display-mode, monitor, VSync, and exact FPS-cap controls embedded in the compact perf overlay.</summary>
[Root]
public class PerfOverlayWindowControls(
    RootRoboto roboto,
    RootScreen screen,
    PerfOverlayOptions options,
    PerfOverlayPresenter presenter,
    PerfOverlayWindowState state)
{
    /// <summary>Total vertical height in logical UI units occupied by the interactive windowing controls section.</summary>
    public const float SectionHeight = 94f;

    private const float PanelWidth = 348f;
    private const float RowHeight = 17f;

    /// <summary>Gets whether an inline FPS input box is currently capturing keyboard digits.</summary>
    public bool IsEditing => state.IsEditing;

    /// <summary>Updates inline exact-FPS editing state for the current frame.</summary>
    public void Update() => state.Update();

    /// <summary>Cancels any active inline FPS edit.</summary>
    public void CancelEdit() => state.CancelEdit();

    /// <summary>Mounts all interactive display, VSync, and FPS controls under <paramref name="panel"/> starting at <paramref name="getTopY"/>.</summary>
    public void Mount(EntMut panel, Func<float> getTopY)
    {
        state.RefreshMonitors(true);

        Node(panel, out var section)
            .SizeRelativeV(Vec2.Zero)
            .OffsetF(() => (0f, getTopY()))
            .SizeV((PanelWidth, SectionHeight));
        {
            Node(section)
                .SizeRelativeV(Vec2.Zero)
                .OffsetV((9f, 0f))
                .SizeV((PanelWidth - 18f, 1f))
                .ColorV(options.Theme.Divider);

            MountModeRow(section, 7f);
            MountVSyncRow(section, 28f);
            MountFpsRow(section, 49f);
            MountBgFpsRow(section, 70f);
        }
    }

    private void MountModeRow(EntMut section, float y)
    {
        MountRowLabel(section, y, "Mode", "Display Mode\nSwitch between windowed, maximized, and borderless fullscreen.");
        MountTogglePill(section, 46f, y, 34f, () => "Win",
            () => !screen.IsFullscreen && screen.WindowState != WindowState.Maximized,
            () => { state.CancelEdit(); screen.Restore(); },
            "Windowed\nRestore to a normal resizable window.");
        MountTogglePill(section, 83f, y, 34f, () => "Max",
            () => !screen.IsFullscreen && screen.WindowState == WindowState.Maximized,
            () => { state.CancelEdit(); screen.Maximize(); },
            "Maximized\nFill the monitor work area with window chrome.");
        MountTogglePill(section, 120f, y, 68f, () => "Borderless",
            () => screen.IsFullscreen,
            () => { state.CancelEdit(); screen.IsFullscreen = true; },
            "Borderless Fullscreen\nFull-screen window with fast Alt-Tab and low latency.");
        MountActionPill(section, 194f, y, 145f, state.FormatMonitorLabel, state.CycleMonitor,
            "Active Display\nClick to move the window to the next connected monitor.");
    }

    private void MountVSyncRow(EntMut section, float y)
    {
        MountRowLabel(section, y, "VSync", "Presentation Sync\nControls whether completed frames wait for display vertical blank.");
        MountTogglePill(section, 46f, y, 56f, () => "Off",
            () => screen.VSyncMode == VSyncMode.Off,
            () => { state.CancelEdit(); screen.VSyncMode = VSyncMode.Off; },
            "VSync Off (Immediate)\nLowest latency and uncapped output; pairs well with VRR.");
        MountTogglePill(section, 106f, y, 56f, () => "On",
            () => screen.VSyncMode == VSyncMode.On,
            () => { state.CancelEdit(); screen.VSyncMode = VSyncMode.On; },
            "VSync On (FIFO)\nPrevents tearing by synchronizing presents to display vblank.");
        MountActionPill(section, 274f, y, 65f, () => "Defaults", () => { state.CancelEdit(); screen.ApplyOptimalDefaults(); },
            "Reset Display Defaults\nRestores AlvorKit's default VSync (Off) and FPS cap settings.");
    }

    private void MountFpsRow(EntMut section, float y)
    {
        MountRowLabel(section, y, "FPS", "Foreground FPS Cap\nFrame-rate limit while the window is focused.");
        MountFpsPreset(section, 46f, y, 28f, 0, "Off", "Uncapped Foreground FPS\nDisables the foreground frame-rate limiter.");
        MountFpsPreset(section, 77f, y, 24f, 60, "60", "Foreground Cap: 60 FPS\nLimits foreground rendering to 60 FPS.");
        MountFpsPreset(section, 104f, y, 28f, 120, "120", "Foreground Cap: 120 FPS\nLimits foreground rendering to 120 FPS.");
        MountFpsPreset(section, 135f, y, 28f, 144, "144", "Foreground Cap: 144 FPS\nLimits foreground rendering to 144 FPS.");
        MountFpsPreset(section, 166f, y, 28f, 240, "240", "Foreground Cap: 240 FPS\nLimits foreground rendering to 240 FPS.");
        MountTogglePill(section, 197f, y, 38f, state.FormatSpecialFpsLabel,
            () => !state.IsEditingForeground && screen.MaxFps == state.ResolveSpecialFpsPreset(),
            () => { state.CancelEdit(); screen.MaxFps = state.ResolveSpecialFpsPreset(); },
            "Adaptive VRR Preset\nMonitor refresh minus 3 FPS (or 360) to stay inside VRR range.");
        MountStepAndEdit(section, y, true, () => screen.MaxFps, v => screen.MaxFps = v, "Uncap",
            "Exact Foreground FPS Cap\nClick to type an exact limit (0 = Uncapped, min 30).\nEnter applies, Esc cancels.",
            "Adjust Foreground FPS\nClick to step by 1 FPS (min 30, or 0 for Uncapped).\nHold Shift to step by 10 FPS.");
    }

    private void MountBgFpsRow(EntMut section, float y)
    {
        MountRowLabel(section, y, "BG", "Background FPS Cap\nFrame-rate limit while the window is unfocused.");
        MountBgPreset(section, 46f, y, 44f, 0, "Match", "Match Foreground FPS\nUses the foreground FPS limit when unfocused.");
        MountBgPreset(section, 93f, y, 26f, 15, "15", "Background Cap: 15 FPS\nLimits rendering to 15 FPS when unfocused.");
        MountBgPreset(section, 122f, y, 26f, 30, "30", "Background Cap: 30 FPS\nLimits rendering to 30 FPS when unfocused.");
        MountBgPreset(section, 151f, y, 26f, 60, "60", "Background Cap: 60 FPS\nLimits rendering to 60 FPS when unfocused.");
        MountStepAndEdit(section, y, false, () => screen.BackgroundMaxFps, v => screen.BackgroundMaxFps = v, "Match",
            "Exact Background FPS Cap\nClick to type an exact unfocused limit (0 = Match, min 15).\nEnter applies, Esc cancels.",
            "Adjust Background FPS\nClick to step by 1 FPS (min 15, or 0 for Match).\nHold Shift to step by 10 FPS.");
    }

    private void MountFpsPreset(EntMut section, float x, float y, float w, int fps, string label, string tooltip) =>
        MountTogglePill(section, x, y, w, () => label,
            () => !state.IsEditingForeground && screen.MaxFps == fps,
            () => { state.CancelEdit(); screen.MaxFps = fps; },
            tooltip);

    private void MountBgPreset(EntMut section, float x, float y, float w, int fps, string label, string tooltip) =>
        MountTogglePill(section, x, y, w, () => label,
            () => !state.IsEditingBackground && screen.BackgroundMaxFps == fps,
            () => { state.CancelEdit(); screen.BackgroundMaxFps = fps; },
            tooltip);

    private void MountStepAndEdit(
        EntMut section,
        float y,
        bool foreground,
        Func<int> get,
        Action<int> set,
        string zeroLabel,
        string editTooltip,
        string stepTooltip)
    {
        MountActionPill(section, 242f, y, 17f, () => "-", () => state.StepCap(foreground, get, set, -1), stepTooltip);
        MountPillCore(section, 261f, y, 59f,
            () => state.FormatEditOrValue(foreground, get(), zeroLabel),
            () => foreground ? state.IsEditingForeground : state.IsEditingBackground,
            () => true,
            () => state.BeginEdit(foreground, get()),
            editTooltip);
        MountActionPill(section, 322f, y, 17f, () => "+", () => state.StepCap(foreground, get, set, 1), stepTooltip);
    }

    private void MountRowLabel(EntMut section, float y, string label, string tooltip) =>
        Node(section)
            .FontV(roboto.Font)
            .FontSizeV(9)
            .SizeRelativeV(Vec2.Zero)
            .OffsetV((9f, y))
            .SizeV((35f, RowHeight))
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(options.Theme.SecondaryText)
            .TextV(label)
            .TooltipV(tooltip);

    private EntMut MountTogglePill(
        EntMut section, float x, float y, float w, Func<ReadOnlySpan<char>> getLabel, Func<bool> isActive, Action onClick, string tooltip) =>
        MountPillCore(section, x, y, w, getLabel, isActive, () => false, onClick, tooltip);

    private EntMut MountActionPill(
        EntMut section, float x, float y, float w, Func<ReadOnlySpan<char>> getLabel, Action onClick, string tooltip) =>
        MountPillCore(section, x, y, w, getLabel, () => false, () => false, onClick, tooltip);

    private EntMut MountPillCore(
        EntMut section,
        float x,
        float y,
        float w,
        Func<ReadOnlySpan<char>> getLabel,
        Func<bool> isActive,
        Func<bool> isEditAccent,
        Action onClick,
        string tooltip)
    {
        var theme = options.Theme;
        Node(section, out var pill)
            .FontV(roboto.Font)
            .FontSizeV(9)
            .SizeRelativeV(Vec2.Zero)
            .OffsetV((x, y))
            .SizeV((w, RowHeight))
            .IsSelectableV(true)
            .CursorV(CursorShape.Hand)
            .TextAlignmentV(Alignment.Center)
            .TextF(getLabel)
            .TextColorF(() => isActive() || pill.IsHoveredR ? theme.PrimaryText : theme.SecondaryText)
            .ColorF(() => PillBackground(pill, isActive(), isEditAccent()))
            .OnClickF(onClick)
            .OnDrawF(() => presenter.DrawBoxBorder(pill, PillBorder(pill, isActive(), isEditAccent())))
            .TooltipV(tooltip);
        return pill;
    }

    private Vec4 PillBackground(EntMut pill, bool active, bool editAccent)
    {
        if (active && editAccent) return new(0.98f, 0.76f, 0.24f, 0.26f);
        if (active) return options.Theme.CpuText with { W = 0.24f };
        return pill.IsHoveredR ? options.Theme.PanelBorder with { W = 0.28f } : options.Theme.GraphBackground;
    }

    private Vec4 PillBorder(EntMut pill, bool active, bool editAccent)
    {
        if (active && editAccent) return new(0.98f, 0.76f, 0.24f, 0.90f);
        if (active) return options.Theme.CpuText with { W = 0.80f };
        return pill.IsHoveredR ? options.Theme.PanelBorder with { W = 0.80f } : options.Theme.GraphBorder;
    }
}
