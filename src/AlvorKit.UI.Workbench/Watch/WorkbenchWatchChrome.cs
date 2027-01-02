namespace AlvorKit;

/// <summary>Interactive <c>--watch</c> chrome with horizontal toolbar, grouped story sidebar, F2 audit overlay, and Alt+Hover readout.</summary>
/// <param name="ui">Root UI runtime hosting the dedicated watch chrome surface.</param>
/// <param name="blend">Root Blend UI toolkit supplying fonts and dark theme palette.</param>
/// <param name="keyboard">Root keyboard read for <c>F2</c> and <c>Alt</c> inspection modifiers.</param>
/// <param name="mouse">Root mouse read for <c>Alt+Hover</c> box inspection.</param>
/// <param name="resolveScale">Resolves physical-pixels-per-logical-unit scale for crisp native DPI chrome.</param>
/// <param name="resolveStorySurface">Resolves the dedicated story <see cref="UiSurface"/> inspected by Alt+Hover and framed on stage.</param>
/// <param name="onSelectStory">Callback mounting a story selected in the sidebar.</param>
/// <param name="onSelectPreset">Callback selecting Fit (<see langword="null"/>) or an explicit simulated viewport preset.</param>
/// <param name="onTriggerReload">Callback triggering an immediate hot reload.</param>
/// <param name="onLayoutChanged">Callback invoked when chrome insets change (e.g., sidebar collapsed/expanded).</param>
internal class WorkbenchWatchChrome(
    RootUi ui,
    RootBlendUi blend,
    RootKeyboard keyboard,
    RootMouse mouse,
    Func<float> resolveScale,
    Func<UiSurface?> resolveStorySurface,
    Action<string> onSelectStory,
    Action<WorkbenchViewportSpec?> onSelectPreset,
    Action onTriggerReload,
    Action onLayoutChanged) : IDisposable
{
    internal const float ToolbarHeight = 36f;
    internal const float SidebarWidth = 248f;
    private const float OverlaySurfaceOrder = 50_000f;
    private const float ButtonHeight = 24f;
    private const float SidebarRowHeight = 26f;
    private const float SidebarHeaderHeight = 22f;
    private const float SidebarScrollStep = 36f;

    private static readonly Vec4 ErrorBorderColor = new(0.92f, 0.24f, 0.24f, 0.95f);
    private static readonly Vec4 WarningBorderColor = new(0.95f, 0.76f, 0.16f, 0.95f);
    private static readonly Vec4 StageFrameColor = new(0.28f, 0.31f, 0.38f, 0.90f);
    private static readonly Vec4 PassPillColor = new(0.13f, 0.48f, 0.26f, 1f);
    private static readonly Vec4 FailPillColor = new(0.74f, 0.18f, 0.18f, 1f);
    private static readonly Vec4 WarnPillColor = new(0.68f, 0.50f, 0.08f, 1f);
    private static readonly Vec4 HoverCardBg = new(0.08f, 0.09f, 0.12f, 0.95f);
    private static readonly Vec4 DividerColor = new(0.22f, 0.24f, 0.29f, 1f);
    private static readonly Vec4 ButtonIdleColor = new(0.19f, 0.20f, 0.24f, 1f);
    private static readonly Vec4 ButtonHoverColor = new(0.26f, 0.28f, 0.34f, 1f);
    private static readonly Vec4 ButtonActiveColor = new(0.24f, 0.46f, 0.76f, 1f);
    private static readonly Vec4 RowHoverColor = new(0.20f, 0.22f, 0.27f, 1f);

    private ChromeState state;

    /// <summary>Gets whether the interactive watch chrome is enabled.</summary>
    internal bool IsVisible => state.Visible;

    /// <summary>Gets whether clean capture suppression is temporarily hiding the chrome.</summary>
    internal bool IsSuppressedForCapture { get => state.SuppressedForCapture; set => SetSuppressed(value); }

    /// <summary>Gets whether the watch chrome is currently rendered and reserving window insets.</summary>
    internal bool IsChromeActive => state.Visible && !state.SuppressedForCapture;

    /// <summary>Gets the physical pixel height reserved at the top of the window for the toolbar.</summary>
    internal float TopInsetPx => IsChromeActive ? MathF.Round(ToolbarHeight * ResolveScaleSafe()) : 0f;

    /// <summary>Gets the physical pixel width reserved on the left of the window for the story sidebar.</summary>
    internal float LeftInsetPx => IsChromeActive && state.SidebarOpen ? MathF.Round(SidebarWidth * ResolveScaleSafe()) : 0f;

    /// <summary>Gets the chrome surface for diagnostic self-auditing in tests.</summary>
    internal UiSurface? Surface => state.Surface;

    /// <summary>Shows or hides the interactive watch chrome surface.</summary>
    internal void SetVisible(bool visible)
    {
        if (state.Visible == visible)
            return;

        state.Visible = visible;

        if (visible)
            EnsureSurface();

        UpdateSurfaceVisibility();
    }

    /// <summary>Updates displayed story list, active story, active preset, generation, and latest audit report.</summary>
    internal void Sync(
        WorkbenchStorySummary[] stories,
        string activeStory,
        WorkbenchViewportSpec? selectedPreset,
        int generation,
        BridgeUiAuditReport? audit)
    {
        state.Stories = stories;
        state.ActiveStory = activeStory;
        state.SelectedPreset = selectedPreset;
        state.Generation = generation;
        state.Audit = audit;

        if (state.Surface != null && state.Surface.Root.IsAlive)
            RebuildUi();
    }

    /// <summary>Processes <c>F2</c> audit overlay toggle and <c>Alt+Hover</c> live box readout each update frame.</summary>
    internal void Update()
    {
        if (!IsChromeActive)
            return;

        if (keyboard.IsKeyPressed(Keys.F2))
        {
            state.ShowAuditWireframes = !state.ShowAuditWireframes;
            RebuildUi();
        }

        var altHeld = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt);
        state.AltInspectActive = altHeld;

        if (altHeld)
            UpdateHoverReadout();
    }

    /// <summary>Disposes the dedicated chrome <see cref="UiSurface"/>.</summary>
    public void Dispose()
    {
        state.Surface?.Dispose();
        state.Surface = null;
    }

    private float ResolveScaleSafe()
    {
        var scale = resolveScale();
        return float.IsFinite(scale) && scale > 0.25f ? scale : 1f;
    }

    private void SetSuppressed(bool suppressed)
    {
        state.SuppressedForCapture = suppressed;
        UpdateSurfaceVisibility();
    }

    private void EnsureSurface()
    {
        if (state.Surface != null && state.Surface.Root.IsAlive)
            return;

        state.SidebarOpen = true;
        state.Surface = ui.Surfaces.Create(ResolveScaleSafe, OverlaySurfaceOrder);
        RebuildUi();
    }

    private void UpdateSurfaceVisibility()
    {
        if (state.Surface == null || !state.Surface.Root.IsAlive)
            return;

        state.Surface.Root.Mutate().IsDisabledV(!IsChromeActive);
    }

    private void RebuildUi()
    {
        var root = (EntMut)state.Surface!.Root;
        NodesClear(root);
        state.Surface.Root.Cleanup();

        var s = blend.S;
        BuildStageOverlayLayer(root);
        BuildToolbar(root, s);

        if (state.SidebarOpen)
            BuildSidebar(root, s);

        BuildHoverCard(root, s);
        RebuildStageOverlays();
        UpdateSurfaceVisibility();
    }

    private void BuildStageOverlayLayer(EntMut root)
    {
        Node(root, out var overlay)
            .IsFloatingV(true)
            .SizeRelativeV((1, 1))
            .IsInputDisabledV(true);
        state.OverlayLayer = overlay;
    }

    private void BuildToolbar(EntMut root, BlendStyle s)
    {
        Node(root, out var toolbar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Top | Alignment.Left)
            .FillWidthV(ToolbarHeight)
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .PaddingV((8, 6, 8, 6))
            .ColorV(s.Palette.Raised);
        {
            AddToolbarButton(toolbar, s, state.SidebarOpen ? "Stories <<" : "Stories >>", false, () =>
            {
                state.SidebarOpen = !state.SidebarOpen;
                RebuildUi();
                onLayoutChanged();
            });

            AddToolbarSeparator(toolbar);

            AddToolbarButton(toolbar, s, "Fit", state.SelectedPreset == null, () => onSelectPreset(null));

            for (var i = 0; i < WorkbenchViewportSpec.WatchPresets.Length; i++)
            {
                var preset = WorkbenchViewportSpec.WatchPresets[i];
                var active = state.SelectedPreset is { } cur
                    && cur.Width == preset.Width
                    && cur.Height == preset.Height
                    && MathF.Abs(cur.Scale - preset.Scale) < 0.01f;
                AddToolbarButton(toolbar, s, FormatPresetLabel(preset), active, () => onSelectPreset(preset));
            }

            AddToolbarSeparator(toolbar);

            AddToolbarButton(toolbar, s, "Reload", false, onTriggerReload);
            AddToolbarButton(toolbar, s, "F2 Audit", state.ShowAuditWireframes, () =>
            {
                state.ShowAuditWireframes = !state.ShowAuditWireframes;
                RebuildUi();
            });

            Spacer(toolbar);

            Node(toolbar)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((0, 0))
                .SizeTextRelativeV((1, 0))
                .SizeV((0, ButtonHeight))
                .FontV(s.TextFont)
                .FontSizeV(12)
                .TextPaddingV((8, 0, 8, 0))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(s.Palette.MutedText)
                .ColorV(s.Palette.Panel)
                .TextF(FormatStageReadout);

            Node(toolbar)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((0, 0))
                .SizeTextRelativeV((1, 0))
                .SizeV((0, ButtonHeight))
                .FontV(s.TextFont)
                .FontSizeV(12)
                .TextPaddingV((10, 0, 10, 0))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(Vec4.One)
                .ColorF(ResolveStatusColor)
                .TextF(FormatStatusBadge);
        }

        BlendStyle.Rule(toolbar, Alignment.Bottom | Alignment.Left, (1, 0), (0, 1), DividerColor);
    }

    private static void AddToolbarButton(
        EntMut toolbar,
        BlendStyle s,
        string label,
        bool isActive,
        Action onClick)
    {
        Node(toolbar, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0, 0))
            .SizeTextRelativeV((1, 0))
            .SizeV((0, ButtonHeight))
            .FontV(s.TextFont)
            .FontSizeV(12)
            .TextPaddingV((10, 0, 10, 0))
            .TextAlignmentV(Alignment.Center)
            .TextColorV(isActive ? Vec4.One : s.Palette.Text)
            .ColorF(() => isActive ? ButtonActiveColor : (btn.IsHoveredR ? ButtonHoverColor : ButtonIdleColor))
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .TextV(label)
            .OnClickF(onClick);
    }

    private static void AddToolbarSeparator(EntMut toolbar) =>
        Node(toolbar)
            .FixedSizeV((1, ButtonHeight - 6f))
            .AlignmentV(Alignment.Vertical)
            .ColorV(DividerColor);

    private void BuildSidebar(EntMut root, BlendStyle s)
    {
        var groups = GroupStoriesByCategory(state.Stories ?? []);
        var rowCount = 0;

        for (var g = 0; g < groups.Count; g++)
            rowCount += 1 + groups[g].Items.Count;

        var contentHeight = 18f + groups.Count * SidebarHeaderHeight
            + (rowCount - groups.Count) * SidebarRowHeight
            + Math.Max(0, rowCount - 1) * 2f;

        Node(root, out var sidebar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Top | Alignment.Left)
            .OffsetV((0, ToolbarHeight))
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0, 1))
            .SizeV((SidebarWidth, -ToolbarHeight))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.None)
            .InnerSpacingV(2f)
            .PaddingV((8, 8, 9, 10))
            .ColorV(s.Palette.Panel)
            .IsScrollableV(true)
            .InnerScrollOffsetF(() =>
            {
                var maxScroll = MathF.Max(0f, contentHeight - sidebar.SizeR.Y);
                state.SidebarScrollY = Math.Clamp(state.SidebarScrollY, 0f, maxScroll);
                return new(0f, -state.SidebarScrollY);
            })
            .OnScrollF(wheel =>
            {
                var maxScroll = MathF.Max(0f, contentHeight - sidebar.SizeR.Y);
                state.SidebarScrollY = Math.Clamp(state.SidebarScrollY - wheel.Y * SidebarScrollStep, 0f, maxScroll);
            });
        {
            for (var g = 0; g < groups.Count; g++)
            {
                var (category, items) = groups[g];

                Node(sidebar)
                    .FillWidthV(SidebarHeaderHeight)
                    .SizeTextRelativeV((0, 0))
                    .FontV(s.TextFont)
                    .FontSizeV(11)
                    .TextPaddingV((8, g == 0 ? 2 : 6, 6, 2))
                    .TextAlignmentV(Alignment.Vertical | Alignment.Left)
                    .TextColorV(s.Palette.MutedText)
                    .TextV(category.ToUpperInvariant());

                for (var i = 0; i < items.Count; i++)
                {
                    var story = items[i];
                    var storyId = story.Id;
                    var selected = string.Equals(storyId, state.ActiveStory, StringComparison.OrdinalIgnoreCase);
                    var displayName = FormatStoryDisplayName(story.Id, category);

                    Node(sidebar, out var row)
                        .FillWidthV(SidebarRowHeight)
                        .SizeTextRelativeV((0, 0))
                        .FontV(s.TextFont)
                        .FontSizeV(13)
                        .TextPaddingV((12, 0, 8, 0))
                        .TextAlignmentV(Alignment.Vertical | Alignment.Left)
                        .TextColorV(selected ? Vec4.One : s.Palette.Text)
                        .ColorF(() => selected ? ButtonActiveColor : (row.IsHoveredR ? RowHoverColor : default))
                        .IsSelectableV(true)
                        .CursorF(() => CursorShape.Hand)
                        .TextV(displayName)
                        .OnClickF(() => onSelectStory(storyId));
                }
            }
        }

        BlendStyle.Rule(sidebar, Alignment.Top | Alignment.Right, (0, 1), (1, 0), DividerColor);
    }

    private void BuildHoverCard(EntMut root, BlendStyle s)
    {
        Node(root, out var card)
            .IsFloatingV(true)
            .IsInputDisabledV(true)
            .SizeRelativeV((0, 0))
            .SizeInnerMaxRelativeV((1, 1))
            .AlignmentV(Alignment.Bottom | Alignment.Right)
            .OffsetV((-12, -12))
            .PaddingV((10, 6, 10, 6))
            .ColorV(HoverCardBg)
            .IsDisabledF(() => !state.AltInspectActive || string.IsNullOrEmpty(state.HoverReadout))
            .Mutate(s.StrongBorder);
        {
            Node(card)
                .SizeRelativeV((0, 0))
                .SizeTextRelativeV((1, 1))
                .FontV(s.TextFont)
                .FontSizeV(12)
                .TextColorV(s.Palette.Text)
                .TextF(() => state.HoverReadout ?? "");
        }
    }

    private void RebuildStageOverlays()
    {
        if (!state.OverlayLayer.IsAlive)
            return;

        NodesClear(state.OverlayLayer);
        var chromeScale = ResolveScaleSafe();

        if (state.SelectedPreset != null && resolveStorySurface() is { Root.IsAlive: true } storySurface)
        {
            var vp = storySurface.CurrentViewport;
            var x = (vp.Min.X / chromeScale) - 1f;
            var y = (vp.Min.Y / chromeScale) - 1f;
            var w = (vp.Size.X / chromeScale) + 2f;
            var h = (vp.Size.Y / chromeScale) + 2f;
            AddOutlineRect(state.OverlayLayer, x, y, w, h, 1f, StageFrameColor);
        }

        if (!state.ShowAuditWireframes || state.Audit == null)
            return;

        var diagnostics = state.Audit.Diagnostics;

        for (var i = 0; i < diagnostics.Length; i++)
        {
            var diag = diagnostics[i];

            if (diag.ScreenRect.Length < 4)
                continue;

            var color = diag.Severity == BridgeUiAuditSeverity.Error ? ErrorBorderColor : WarningBorderColor;
            var x = diag.ScreenRect[0] / chromeScale;
            var y = diag.ScreenRect[1] / chromeScale;
            var w = MathF.Max(6f, diag.ScreenRect[2] / chromeScale);
            var h = MathF.Max(6f, diag.ScreenRect[3] / chromeScale);
            AddOutlineRect(state.OverlayLayer, x, y, w, h, 2f, color);
            AddAuditTag(state.OverlayLayer, blend.S, x, y, diag.Code, color);
        }
    }

    private static void AddAuditTag(EntMut parent, BlendStyle s, float x, float y, string code, Vec4 borderColor)
    {
        var label = code.StartsWith("UI_", StringComparison.OrdinalIgnoreCase) ? code[3..] : code;
        var tagY = y >= ToolbarHeight + 18f ? y - 17f : y + 2f;

        Node(parent, out var pill)
            .IsFloatingV(true)
            .IsInputDisabledV(true)
            .SizeRelativeV((0, 0))
            .SizeTextRelativeV((1, 0))
            .AlignmentV(Alignment.Top | Alignment.Left)
            .OffsetV((x, tagY))
            .SizeV((0, 16))
            .FontV(s.TextFont)
            .FontSizeV(10)
            .TextPaddingV((5, 0, 5, 0))
            .TextAlignmentV(Alignment.Center)
            .TextColorV(Vec4.One)
            .ColorV(HoverCardBg)
            .TextV(label);
        {
            BlendStyle.Rule(pill, Alignment.Top | Alignment.Left, (1, 0), (0, 1), borderColor);
            BlendStyle.Rule(pill, Alignment.Bottom | Alignment.Left, (1, 0), (0, 1), borderColor);
            BlendStyle.Rule(pill, Alignment.Top | Alignment.Left, (0, 1), (1, 0), borderColor);
            BlendStyle.Rule(pill, Alignment.Top | Alignment.Right, (0, 1), (1, 0), borderColor);
        }
    }

    private static void AddOutlineRect(EntMut parent, float x, float y, float w, float h, float thickness, Vec4 color)
    {
        Node(parent, out var frame)
            .IsFloatingV(true)
            .IsInputDisabledV(true)
            .SizeRelativeV((0, 0))
            .AlignmentV(Alignment.Top | Alignment.Left)
            .OffsetV((x, y))
            .SizeV((w, h));
        {
            BlendStyle.Rule(frame, Alignment.Top | Alignment.Left, (1, 0), (0, thickness), color);
            BlendStyle.Rule(frame, Alignment.Bottom | Alignment.Left, (1, 0), (0, thickness), color);
            BlendStyle.Rule(frame, Alignment.Top | Alignment.Left, (0, 1), (thickness, 0), color);
            BlendStyle.Rule(frame, Alignment.Top | Alignment.Right, (0, 1), (thickness, 0), color);
        }
    }

    private void UpdateHoverReadout()
    {
        var storySurface = resolveStorySurface();

        if (storySurface == null || !storySurface.Root.IsAlive)
            return;

        var pointer = mouse.Position;
        var capture = WorkbenchUiCapture.Capture(ui, storySurface);
        BridgeUiNodeCapture? best = null;

        for (var s = 0; s < capture.Surfaces.Length; s++)
        {
            var nodes = capture.Surfaces[s].Nodes;

            for (var i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                var r = node.ScreenRect;

                if (pointer.X >= r.Min.X && pointer.X <= r.Max.X && pointer.Y >= r.Min.Y && pointer.Y <= r.Max.Y)
                {
                    if (best == null || node.Depth >= best.Value.Depth)
                        best = node;
                }
            }
        }

        if (best is not { } hit)
        {
            state.HoverReadout = null;
            return;
        }

        var keyLabel = string.IsNullOrEmpty(hit.UiKey) ? "(no key)" : "#" + hit.UiKey;
        state.HoverReadout = string.Format(
            CultureInfo.InvariantCulture,
            "{0} {1} | Pos=({2:0.#},{3:0.#}) Size=({4:0.#}x{5:0.#}) Pad=({6:0.#},{7:0.#},{8:0.#},{9:0.#})",
            hit.Kind, keyLabel,
            hit.Rect.Min.X, hit.Rect.Min.Y,
            hit.Rect.Size.X, hit.Rect.Size.Y,
            hit.Padding.X, hit.Padding.Y, hit.Padding.Z, hit.Padding.W);
    }

    private Vec4 ResolveStatusColor()
    {
        if (state.Audit == null)
            return blend.S.Palette.Panel;

        if (state.Audit.ErrorCount > 0)
            return FailPillColor;

        return state.Audit.WarningCount > 0 ? WarnPillColor : PassPillColor;
    }

    private ReadOnlySpan<char> FormatStageReadout()
    {
        if (state.SelectedPreset is { } preset)
            return preset.Canonical;

        if (resolveStorySurface() is { Root.IsAlive: true } surface)
        {
            var size = surface.Size;
            return string.Format(
                CultureInfo.InvariantCulture,
                "Fit {0:0}x{1:0} @{2:0.0##}x",
                size.X, size.Y, surface.CurrentScale);
        }

        return "Fit";
    }

    private ReadOnlySpan<char> FormatStatusBadge()
    {
        var gen = state.Generation;

        if (state.Audit == null)
            return $"Gen {gen}";

        if (state.Audit.ErrorCount > 0)
            return $"FAIL {state.Audit.ErrorCount}E | Gen {gen}";

        if (state.Audit.WarningCount > 0)
            return $"WARN {state.Audit.WarningCount}W | Gen {gen}";

        return $"PASS | Gen {gen}";
    }

    private static List<(string Category, List<WorkbenchStorySummary> Items)> GroupStoriesByCategory(
        WorkbenchStorySummary[] stories)
    {
        List<(string Category, List<WorkbenchStorySummary> Items)> groups = [];
        Dictionary<string, int> indexByCategory = [with(StringComparer.OrdinalIgnoreCase)];

        for (var i = 0; i < stories.Length; i++)
        {
            var story = stories[i];
            var category = string.IsNullOrWhiteSpace(story.Category) ? "General" : story.Category;

            if (!indexByCategory.TryGetValue(category, out var idx))
            {
                idx = groups.Count;
                indexByCategory[category] = idx;
                groups.Add((category, []));
            }

            groups[idx].Items.Add(story);
        }

        return groups;
    }

    private static string FormatStoryDisplayName(string storyId, string category)
    {
        var name = storyId;
        var prefix = category + "/";

        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            name = name[prefix.Length..];
        else
        {
            var slash = name.IndexOf('/');

            if (slash >= 0 && slash < name.Length - 1)
                name = name[(slash + 1)..];
        }

        return name.Replace('_', ' ');
    }

    private static string FormatPresetLabel(WorkbenchViewportSpec preset) => preset.Width switch
    {
        1280 => "720p",
        1600 => "900p",
        1920 => "1080p@1.5",
        3840 => "4K@2x",
        _ => preset.Canonical,
    };

    private struct ChromeState
    {
        public UiSurface? Surface;
        public EntMut OverlayLayer;
        public WorkbenchStorySummary[]? Stories;
        public string? ActiveStory;
        public WorkbenchViewportSpec? SelectedPreset;
        public BridgeUiAuditReport? Audit;
        public string? HoverReadout;
        public float SidebarScrollY;
        public int Generation;
        public bool Visible;
        public bool SidebarOpen;
        public bool ShowAuditWireframes;
        public bool AltInspectActive;
        public bool SuppressedForCapture;
    }
}
