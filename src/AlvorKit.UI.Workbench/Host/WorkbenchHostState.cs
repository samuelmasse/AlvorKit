namespace AlvorKit;

/// <summary>Root engine <see cref="State"/> hosting headless GPU rendering, hot reload, loopback server, and watch chrome.</summary>
[Root]
[ExcludeFromCodeCoverage]
internal class WorkbenchHostState : State, IWorkbenchBackend
{
    private const int DefaultSettleFrames = 2;
    private const int MaxResizeWaitFrames = 5;
    private const float StorySurfaceOrder = 100f;
    private const float StageMattePadding = 12f;

    private readonly RootScope root;
    private readonly RootUi ui;
    private readonly RootScale rootScale;
    private readonly WindowLoop window;
    private readonly IWindowHost windowHost;
    private readonly IFramebufferCapture capture;
    private readonly WorkbenchHostLaunchOptions launch;
    private readonly ConcurrentQueue<Action> mainThreadQueue = new();
    private HostRuntime host;
    private SnapshotState snapshot;
    private CaptureState pending;

    /// <inheritdoc />
    public bool IsWindowVisible
    {
        get
        {
            lock (snapshot.Gate)
                return snapshot.WindowVisible;
        }
    }

    /// <summary>Constructs the workbench root state via <see cref="RootScope"/> dependency injection.</summary>
    public WorkbenchHostState(
        RootScope root,
        RootBackbuffer backbuffer,
        RootUi ui,
        RootScale rootScale,
        RootBlendUi blend,
        RootKeyboard keyboard,
        RootMouse mouse,
        RootInputActions inputActions,
        WindowLoop window,
        IWindowHost windowHost,
        IFramebufferCapture capture,
        WorkbenchHostLaunchOptions launch)
    {
        this.root = root;
        this.ui = ui;
        this.rootScale = rootScale;
        this.window = window;
        this.windowHost = windowHost;
        this.capture = capture;
        this.launch = launch;

        snapshot = new()
        {
            Gate = new(),
            Viewport = WorkbenchViewportSpec.Hd720,
            Story = "",
            Stories = [],
            WindowVisible = launch.StartVisible,
        };

        host = new()
        {
            Backbuffer = backbuffer,
            Fixtures = new(),
            Loader = new(),
            InputBridge = new(windowHost, ui, inputActions),
            WatchChrome = new(
                ui, blend, keyboard, mouse,
                ResolveChromeScale,
                () => host.StorySurface,
                storyId => mainThreadQueue.Enqueue(() => MountImmediate(storyId, null, null, true)),
                preset => mainThreadQueue.Enqueue(() => SelectWatchPreset(preset)),
                () => mainThreadQueue.Enqueue(() => ExecuteReload(null)),
                () => mainThreadQueue.Enqueue(RefreshWatchStage)),
        };
    }

    /// <inheritdoc />
    public override void Load()
    {
        var spec = launch.Spec;
        spec.ResolveGraph(out var projectPath, out var repoRoot, out var projects);
        spec.ConfigureFixtures?.Invoke(root, host.Fixtures);

        host.Compiler = new(projects, spec.ExtraReferencePaths, spec.ExtraGenerators, spec.AttemptEnc);
        var fingerprint = WorkbenchBaseFingerprint.ComputeCurrentProcess(projects);
        var serverOptions = new WorkbenchServerOptions(
            spec.Name,
            repoRoot,
            projectPath,
            fingerprint,
            spec.Port,
            spec.PortCount,
            spec.ManifestDirectory ?? WorkbenchManifestStore.DefaultDirectory,
            spec.IdleTimeout,
            WorkbenchServerOptions.DefaultHistoryCapacity,
            WorkbenchServerOptions.DefaultVerifyCacheCapacity);

        host.Server = new(this, serverOptions);
        host.Server.Start();
        host.Watcher = new(projects, dirs => mainThreadQueue.Enqueue(() => ExecuteReload(dirs)));

        window.BeforeBufferSwap += OnBeforeBufferSwap;
        host.StorySurface = ui.Surfaces.Create(ResolveStoryViewport, ResolveStoryScale, StorySurfaceOrder);

        var hasExplicitViewport = WorkbenchViewportSpec.TryParse(launch.InitialViewport, out var parsedVp);
        var initialViewport = hasExplicitViewport ? parsedVp : WorkbenchViewportSpec.Hd720;

        if (launch.StartVisible)
        {
            host.WatchPreset = hasExplicitViewport ? parsedVp : WorkbenchViewportSpec.Hd900;
            SetWindowVisibleCore(true);
            ApplyViewport(ResolveEffectiveWatchViewport());
        }
        else
        {
            ApplyViewport(initialViewport);
            SetWindowVisibleCore(false);
        }

        var initialReload = ExecuteReload(null);

        if (initialReload.Ok)
        {
            var initialStory = launch.InitialStory ?? spec.DefaultStory;

            if (string.IsNullOrWhiteSpace(initialStory) && host.Loader.Registry.Count > 0)
                initialStory = host.Loader.Registry.Stories[0].Id;

            if (!string.IsNullOrWhiteSpace(initialStory))
                MountImmediate(initialStory, null, null, false);
        }
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (pending.IsMountingStory)
            return;

        while (mainThreadQueue.TryDequeue(out var work))
            work();

        host.WatchChrome.Update();

        if (host.WatchChrome.IsChromeActive && pending.VerifySession == null)
        {
            var currentSize = windowHost.ClientSize;

            if (currentSize != host.LastWatchWindowSize && currentSize.X >= 64 && currentSize.Y >= 64)
            {
                host.LastWatchWindowSize = currentSize;
                RefreshWatchStage();
            }
        }

        if (pending.VerifySession != null && !pending.CaptureArmed)
            AdvanceVerifySession();

        if (pending.CaptureArmed && pending.SettleFrames > 0)
        {
            var size = windowHost.ClientSize;
            var expectExactWindowSize = pending.VerifySession != null || !host.WatchChrome.IsChromeActive;
            var matchesSize = !expectExactWindowSize
                || ((int)size.X == pending.TargetViewport.Width && (int)size.Y == pending.TargetViewport.Height);

            if (matchesSize || pending.ResizeWaits >= MaxResizeWaitFrames)
                pending.SettleFrames--;
            else pending.ResizeWaits++;
        }
    }

    /// <inheritdoc />
    public override void Render() => host.Backbuffer.Clear(new Vec4(0.05f, 0.055f, 0.07f, 1f));

    /// <inheritdoc />
    public override void Unload()
    {
        window.BeforeBufferSwap -= OnBeforeBufferSwap;
        ClearActiveStory();
        host.StorySurface?.Dispose();
        host.StorySurface = null;
        host.Watcher?.Dispose();
        host.WatchChrome.Dispose();
        host.Server?.Dispose();
        host.Loader.Dispose();
        host.Compiler?.Dispose();
    }

    /// <inheritdoc />
    public WorkbenchStatusSnapshot GetStatus()
    {
        lock (snapshot.Gate)
        {
            return new(
                snapshot.Story,
                snapshot.Viewport.Canonical,
                snapshot.Audit?.ErrorCount ?? 0,
                snapshot.Audit?.WarningCount ?? 0,
                snapshot.Generation,
                snapshot.WindowVisible,
                snapshot.Audit);
        }
    }

    /// <inheritdoc />
    public BridgeUiAuditReport? GetLatestAudit()
    {
        lock (snapshot.Gate)
            return snapshot.Audit;
    }

    /// <inheritdoc />
    public WorkbenchStorySummary[] GetStories()
    {
        lock (snapshot.Gate)
            return snapshot.Stories;
    }

    /// <inheritdoc />
    public byte[]? GetLatestFramePng()
    {
        lock (snapshot.Gate)
            return snapshot.LatestPng;
    }

    /// <inheritdoc />
    public WorkbenchMountResult Mount(string storyId, string? viewportSpec)
    {
        var tcs = new TaskCompletionSource<WorkbenchMountResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        mainThreadQueue.Enqueue(() => MountImmediate(storyId, viewportSpec, tcs, true));
        return tcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public WorkbenchReloadResult Reload(string[]? projectPaths)
    {
        var tcs = new TaskCompletionSource<WorkbenchReloadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        mainThreadQueue.Enqueue(() => tcs.TrySetResult(ExecuteReload(projectPaths)));
        return tcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public WorkbenchVerifyResult Verify(WorkbenchVerifyRequest request)
    {
        var tcs = new TaskCompletionSource<WorkbenchVerifyResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        mainThreadQueue.Enqueue(() => BeginVerify(request, false, tcs));
        return tcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public WorkbenchVerifyResult RunGallery(string[]? viewports, string? outDir)
    {
        var req = new WorkbenchVerifyRequest(null, viewports, null, outDir, null, null);
        var tcs = new TaskCompletionSource<WorkbenchVerifyResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        mainThreadQueue.Enqueue(() => BeginVerify(req, true, tcs));
        return tcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public WorkbenchInteractResult Interact(WorkbenchInteractRequest request)
    {
        var tcs = new TaskCompletionSource<WorkbenchInteractResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        mainThreadQueue.Enqueue(() => tcs.TrySetResult(ExecuteInteract(request)));
        return tcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public bool SetWindowVisible(bool visible)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        mainThreadQueue.Enqueue(() =>
        {
            SetWindowVisibleCore(visible);
            tcs.TrySetResult(IsWindowVisible);
        });
        return tcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public void RequestShutdown() => mainThreadQueue.Enqueue(windowHost.Close);

    private void BeginVerify(
        WorkbenchVerifyRequest request,
        bool galleryOnly,
        TaskCompletionSource<WorkbenchVerifyResult> completion)
    {
        var runId = "run-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);

        if (!TryEnsureCompiledUpToDate(request.ReloadProjects, out var failedReload))
        {
            completion.TrySetResult(new(
                false, runId, 0, 1, 0, failedReload!.DurationMs, null, null, null, [],
                failedReload.Error, DateTimeOffset.UtcNow));
            return;
        }

        if (host.Loader.Registry.Count == 0 && !string.IsNullOrWhiteSpace(host.LastReloadError))
        {
            completion.TrySetResult(new(
                false, runId, 0, 0, 0, 0, null, null, null, [], host.LastReloadError, DateTimeOffset.UtcNow));
            return;
        }

        IMenuStory[] stories;

        if (galleryOnly)
            stories = host.Loader.Registry.GetReferenceGallery();
        else if (request.Stories is { Length: > 0 })
            stories = host.Loader.Registry.Match(request.Stories);
        else stories = [.. host.Loader.Registry.Stories];

        if (stories.Length == 0)
        {
            completion.TrySetResult(new(true, runId, 0, 0, 0, 0, null, null, null, [], null, DateTimeOffset.UtcNow));
            return;
        }

        var viewports = WorkbenchViewportSpec.ParseList(request.Viewports, launch.Spec.DefaultViewports);
        List<(string, WorkbenchViewportSpec)> pairs = [];

        for (var s = 0; s < stories.Length; s++)
        {
            for (var v = 0; v < viewports.Length; v++)
                pairs.Add((stories[s].Id, viewports[v]));
        }

        host.WatchChrome.IsSuppressedForCapture = true;
        pending.VerifySession = new(
            runId, [.. pairs], request.OutDir, request.ContactSheetPath, request.AuditJsonPath, completion);
        AdvanceVerifySession();
    }

    private void AdvanceVerifySession()
    {
        var session = pending.VerifySession!;

        if (session.IsComplete)
        {
            pending.VerifySession = null;
            host.WatchChrome.IsSuppressedForCapture = false;
            session.Finish(host.Server!);
            return;
        }

        var (storyId, vp) = session.Current;
        session.BeginTile();

        if (!MountStoryCore(storyId, vp, out var error))
        {
            pending.VerifySession = null;
            host.WatchChrome.IsSuppressedForCapture = false;
            session.Fail(error ?? $"Failed to mount '{storyId}'.");
            return;
        }

        ArmCapture(vp, null);
    }

    private void MountImmediate(
        string storyId,
        string? viewportSpec,
        TaskCompletionSource<WorkbenchMountResult>? completion,
        bool allowAutoReload)
    {
        if (allowAutoReload && !TryEnsureCompiledUpToDate(null, out var failedReload))
        {
            completion?.TrySetResult(new(false, storyId, snapshot.Viewport.Canonical, 0, 0, null, failedReload!.Error));
            return;
        }

        var vp = host.WatchChrome.IsChromeActive ? ResolveEffectiveWatchViewport() : snapshot.Viewport;

        if (!string.IsNullOrWhiteSpace(viewportSpec))
        {
            if (!WorkbenchViewportSpec.TryParse(viewportSpec, out vp))
            {
                var message = $"Invalid viewport '{viewportSpec}'.";
                completion?.TrySetResult(new(false, storyId, snapshot.Viewport.Canonical, 0, 0, null, message));
                return;
            }

            if (host.WatchChrome.IsChromeActive)
                host.WatchPreset = vp;
        }

        if (!MountStoryCore(storyId, vp, out var error))
        {
            completion?.TrySetResult(new(false, storyId, vp.Canonical, 0, 0, null, error));
            return;
        }

        SyncWatchChrome();
        ArmCapture(vp, completion);
    }

    private bool MountStoryCore(string storyId, WorkbenchViewportSpec vp, out string? error)
    {
        if (!host.Loader.Registry.TryGet(storyId, out var story))
        {
            error = $"Unknown story '{storyId}'.";
            return false;
        }

        ApplyViewport(vp);
        ClearActiveStory();

        var slot = EnsureStorySlot();
        var scopeBuilder = new WorkbenchScopeBuilder(root);
        var context = new WorkbenchStoryContext(slot, root, scopeBuilder, host.Fixtures);
        host.ActiveScopeBuilder = scopeBuilder;
        host.ActiveStoryId = story.Id;
        host.ActiveStoryExpectNoScroll = story.ExpectNoScrollOverflow;

        pending.IsMountingStory = true;

        try
        {
            host.InputBridge.ResetInputState();
            story.Mount(context);
            host.InputBridge.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
            var surface = host.StorySurface ?? ui.Default;
            var driver = new WorkbenchDriver(
                ui, surface, host.InputBridge, story.Id, PublishInteraction, story.ExpectNoScrollOverflow);
            story.Play(driver);
            host.InputBridge.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
        }
        catch (Exception ex)
        {
            ClearActiveStory();
            error = $"Story '{storyId}' failed during mount/play: {ex.Message}";
            return false;
        }
        finally
        {
            pending.IsMountingStory = false;
        }

        UpdateSnapshotStory(story.Id, vp);
        error = null;
        return true;
    }

    private bool TryEnsureCompiledUpToDate(string[]? requestedProjects, out WorkbenchReloadResult? failedReload)
    {
        var hasExplicit = requestedProjects is { Length: > 0 };

        if (!hasExplicit && (host.Compiler == null || !host.Compiler.HasDirtySources()))
        {
            failedReload = null;
            return true;
        }

        var reload = ExecuteReloadCore(requestedProjects, false);

        if (!reload.Ok)
        {
            failedReload = reload;
            return false;
        }

        failedReload = null;
        return true;
    }

    private WorkbenchReloadResult ExecuteReload(string[]? projectPaths) =>
        ExecuteReloadCore(projectPaths, true);

    private WorkbenchReloadResult ExecuteReloadCore(string[]? projectPaths, bool remountActiveStory)
    {
        var bundle = host.Compiler!.CompileOrPatch(projectPaths ?? [], host.Loader.FindLoadedAssembly);

        if (!bundle.Ok)
        {
            host.LastReloadError = bundle.Error ?? "Workbench reload failed.";
            var failed = new WorkbenchReloadResult(
                false, bundle.Tier, bundle.ChangedAssembly, bundle.ChangedFiles,
                bundle.DurationMs, host.Loader.Generation, bundle.EncNote, bundle.Error, DateTimeOffset.UtcNow);
            host.Server?.Events.Publish("reload", failed);
            return failed;
        }

        var prevStory = host.ActiveStoryId;
        var generation = host.Loader.Swap(bundle, ClearActiveStory);
        host.LastReloadError = null;
        var summaries = BuildStorySummaries();

        lock (snapshot.Gate)
        {
            snapshot.Generation = generation;
            snapshot.Stories = summaries;
        }

        var result = new WorkbenchReloadResult(
            true, bundle.Tier, bundle.ChangedAssembly, bundle.ChangedFiles,
            bundle.DurationMs, generation, bundle.EncNote, null, DateTimeOffset.UtcNow);
        host.Server?.Events.Publish("reload", result);

        if (remountActiveStory && !string.IsNullOrWhiteSpace(prevStory) && host.Loader.Registry.TryGet(prevStory, out _))
            MountImmediate(prevStory, null, null, false);
        else SyncWatchChrome();

        return result;
    }

    private WorkbenchInteractResult ExecuteInteract(WorkbenchInteractRequest request)
    {
        var storyId = host.ActiveStoryId ?? "";
        var surface = host.StorySurface ?? ui.Default;
        var driver = new WorkbenchDriver(ui, surface, host.InputBridge, storyId, PublishInteraction);

        try
        {
            var action = request.Action.Trim().ToLowerInvariant();
            WorkbenchInteractResult result = action switch
            {
                "click-text" => driver.ClickText(request.Text ?? "", request.Exact, request.Index),
                "hover-text" => driver.HoverText(request.Text ?? "", request.Exact, request.Index),
                "click-id" => driver.ClickId(request.Key ?? ""),
                "press-key" when Enum.TryParse<Keys>(request.Key, true, out var key) => driver.PressKey(key),
                _ => new(false, request.Action, request.Text ?? request.Key, null, null, 0f, 0f,
                    DateTimeOffset.UtcNow, $"Unsupported interact action '{request.Action}'."),
            };

            if (result.Ok)
                ArmCapture(snapshot.Viewport, null);

            return result;
        }
        catch (Exception ex)
        {
            return new(false, request.Action, request.Text ?? request.Key, null, null, 0f, 0f, DateTimeOffset.UtcNow, ex.Message);
        }
    }

    private void OnBeforeBufferSwap()
    {
        if (!pending.CaptureArmed || pending.SettleFrames > 0)
            return;

        pending.CaptureArmed = false;
        var size = windowHost.ClientSize;

        if (size.X == 0 || size.Y == 0)
            return;

        var rgba = capture.CaptureRgba(size);
        var png = BridgePngEncoder.EncodeRgba(rgba, (int)size.X, (int)size.Y, 0).Bytes;
        var storyId = host.ActiveStoryId ?? "";
        var vp = pending.TargetViewport;
        var surface = host.StorySurface ?? ui.Default;
        var audit = BridgeEngineUiAuditor.AuditSurface(ui, surface, storyId, host.ActiveStoryExpectNoScroll);

        lock (snapshot.Gate)
        {
            snapshot.Audit = audit;
            snapshot.LatestPng = png;
        }

        host.Server?.PublishFrame(storyId, vp.Canonical, vp.Scale, (int)size.X, (int)size.Y, audit, png);

        if (pending.MountCompletion is { } mountTcs)
        {
            pending.MountCompletion = null;
            mountTcs.TrySetResult(new(true, storyId, vp.Canonical, audit.ErrorCount, audit.WarningCount, audit, null));
        }

        if (pending.VerifySession != null)
            pending.VerifySession.RecordTile(storyId, vp, (int)size.X, (int)size.Y, rgba, png, audit);
        else SyncWatchChrome();
    }

    private void SelectWatchPreset(WorkbenchViewportSpec? preset)
    {
        host.WatchPreset = preset;
        RefreshWatchStage();
    }

    private void RefreshWatchStage()
    {
        var effective = ResolveEffectiveWatchViewport();
        ApplyViewport(effective);
        SyncWatchChrome();
        ArmCapture(effective, null);
    }

    private void ApplyViewport(WorkbenchViewportSpec vp)
    {
        lock (snapshot.Gate)
            snapshot.Viewport = vp;

        if (!host.WatchChrome.IsChromeActive)
            windowHost.ClientSize = vp.CanvasSize;

        var surfaceScale = ResolveStoryScale();
        ui.Scale.Scale = surfaceScale;
        rootScale.Numerator = Math.Max(1, (int)MathF.Round(surfaceScale * 4f));
        rootScale.Denominator = 4;
    }

    private void SetWindowVisibleCore(bool visible)
    {
        if (visible && !host.WatchWindowInitialized)
        {
            host.WatchWindowInitialized = true;
            host.WatchPreset ??= WorkbenchViewportSpec.Hd900;
            var watchSize = ComputeDefaultWatchWindowSize();
            windowHost.ClientSize = watchSize;
            host.LastWatchWindowSize = watchSize;
        }

        windowHost.IsVisible = visible;
        host.WatchChrome.SetVisible(visible);

        lock (snapshot.Gate)
            snapshot.WindowVisible = visible;

        if (visible)
        {
            var effective = ResolveEffectiveWatchViewport();
            ApplyViewport(effective);
            SyncWatchChrome();

            if (!string.IsNullOrWhiteSpace(host.ActiveStoryId))
                ArmCapture(effective, null);
        }
        else SyncWatchChrome();
    }

    private Vec2u ComputeDefaultWatchWindowSize()
    {
        var mon = windowHost.MonitorSize;

        if (mon.X >= 1280 && mon.Y >= 720)
        {
            var width = Math.Clamp((int)MathF.Round(mon.X * 0.86f), 1360, 2240);
            var height = Math.Clamp((int)MathF.Round(mon.Y * 0.84f), 820, 1340);
            return new((uint)width, (uint)height);
        }

        return new(1600, 920);
    }

    private float ResolveChromeScale()
    {
        var monScale = windowHost.MonitorScale;
        return float.IsFinite(monScale) && monScale > 0.25f ? MathF.Max(1f, monScale) : 1f;
    }

    private WorkbenchViewportSpec ResolveEffectiveWatchViewport()
    {
        if (host.WatchPreset is { } preset)
            return preset;

        var vp = ResolveStoryViewport();
        var scale = ResolveChromeScale();
        var w = Math.Max(64, (int)MathF.Round(vp.Size.X));
        var h = Math.Max(64, (int)MathF.Round(vp.Size.Y));
        return new(w, h, scale);
    }

    private Box2 ResolveStoryViewport()
    {
        var size = windowHost.ClientSize;
        var canvasW = MathF.Max(64f, size.X);
        var canvasH = MathF.Max(64f, size.Y);

        if (!host.WatchChrome.IsChromeActive)
            return new(Vec2.Zero, new Vec2(canvasW, canvasH));

        var left = host.WatchChrome.LeftInsetPx;
        var top = host.WatchChrome.TopInsetPx;
        var stageW = MathF.Max(64f, canvasW - left);
        var stageH = MathF.Max(64f, canvasH - top);

        if (host.WatchPreset is not { } preset)
            return new(new Vec2(left, top), new Vec2(left + stageW, top + stageH));

        var pad = MathF.Round(StageMattePadding * ResolveChromeScale());
        var availW = MathF.Max(64f, stageW - pad * 2f);
        var availH = MathF.Max(64f, stageH - pad * 2f);
        var fit = MathF.Min(1f, MathF.Min(availW / preset.Width, availH / preset.Height));
        var viewW = MathF.Max(64f, MathF.Round(preset.Width * fit));
        var viewH = MathF.Max(64f, MathF.Round(preset.Height * fit));
        var minX = left + MathF.Floor((stageW - viewW) * 0.5f);
        var minY = top + MathF.Floor((stageH - viewH) * 0.5f);
        return new(new Vec2(minX, minY), new Vec2(minX + viewW, minY + viewH));
    }

    private float ResolveStoryScale()
    {
        if (!host.WatchChrome.IsChromeActive)
        {
            lock (snapshot.Gate)
                return MathF.Max(0.25f, snapshot.Viewport.Scale);
        }

        if (host.WatchPreset is not { } preset)
            return ResolveChromeScale();

        var size = windowHost.ClientSize;
        var stageW = MathF.Max(64f, size.X - host.WatchChrome.LeftInsetPx);
        var stageH = MathF.Max(64f, size.Y - host.WatchChrome.TopInsetPx);
        var pad = MathF.Round(StageMattePadding * ResolveChromeScale());
        var availW = MathF.Max(64f, stageW - pad * 2f);
        var availH = MathF.Max(64f, stageH - pad * 2f);
        var fit = MathF.Min(1f, MathF.Min(availW / preset.Width, availH / preset.Height));
        return MathF.Max(0.25f, preset.Scale * fit);
    }

    private void ArmCapture(WorkbenchViewportSpec vp, TaskCompletionSource<WorkbenchMountResult>? mountCompletion)
    {
        pending.TargetViewport = vp;
        pending.SettleFrames = DefaultSettleFrames;
        pending.ResizeWaits = 0;
        pending.MountCompletion = mountCompletion;
        pending.CaptureArmed = true;
    }

    private EntMut EnsureStorySlot()
    {
        if (host.StorySlot.IsAlive)
            return host.StorySlot;

        var surface = host.StorySurface ?? ui.Default;
        Node((EntMut)surface.Root, out var slot)
            .SizeRelativeV((1, 1));
        host.StorySlot = slot;
        return slot;
    }

    private void ClearActiveStory()
    {
        if (host.StorySlot.IsAlive)
        {
            NodesClear(host.StorySlot);

            while (NodeStackCount(host.StorySlot) > 0)
                NodeStackPop(host.StorySlot);
        }

        ui.Tooltip.Hide();
        ui.Mouse.Release();

        var surface = host.StorySurface ?? ui.Default;

        if (surface.Root.IsAlive)
            surface.Root.Cleanup();

        host.ActiveScopeBuilder?.Dispose();
        host.ActiveScopeBuilder = null;
        host.ActiveStoryExpectNoScroll = false;
    }

    private void UpdateSnapshotStory(string storyId, WorkbenchViewportSpec vp)
    {
        lock (snapshot.Gate)
        {
            snapshot.Story = storyId;
            snapshot.Viewport = vp;
        }
    }

    private void SyncWatchChrome()
    {
        WorkbenchStorySummary[] stories;
        string story;
        int gen;
        BridgeUiAuditReport? audit;

        lock (snapshot.Gate)
        {
            stories = snapshot.Stories;
            story = snapshot.Story;
            gen = snapshot.Generation;
            audit = snapshot.Audit;
        }

        host.WatchChrome.Sync(stories, story, host.WatchPreset, gen, audit);
    }

    private WorkbenchStorySummary[] BuildStorySummaries()
    {
        var list = host.Loader.Registry.Stories;
        var result = new WorkbenchStorySummary[list.Count];

        for (var i = 0; i < list.Count; i++)
            result[i] = new(list[i].Id, list[i].Category, list[i].IsReferenceGallery);

        return result;
    }

    private void PublishInteraction(WorkbenchInteractResult result) =>
        host.Server?.Events.Publish("interaction", result);

    private struct HostRuntime
    {
        public RootBackbuffer Backbuffer;
        public WorkbenchFixtures Fixtures;
        public WorkbenchStoryLoader Loader;
        public WorkbenchAgentInputBridge InputBridge;
        public WorkbenchWatchChrome WatchChrome;
        public UiSurface? StorySurface;
        public WorkbenchViewportSpec? WatchPreset;
        public Vec2u LastWatchWindowSize;
        public bool WatchWindowInitialized;
        public WorkbenchCompiler? Compiler;
        public WorkbenchServer? Server;
        public WorkbenchFileWatcher? Watcher;
        public WorkbenchScopeBuilder? ActiveScopeBuilder;
        public EntMut StorySlot;
        public string? ActiveStoryId;
        public bool ActiveStoryExpectNoScroll;
        public string? LastReloadError;
    }

    private struct SnapshotState
    {
        public Lock Gate;
        public WorkbenchViewportSpec Viewport;
        public string Story;
        public WorkbenchStorySummary[] Stories;
        public BridgeUiAuditReport? Audit;
        public byte[]? LatestPng;
        public int Generation;
        public bool WindowVisible;
    }

    private struct CaptureState
    {
        public WorkbenchViewportSpec TargetViewport;
        public WorkbenchVerifySession? VerifySession;
        public TaskCompletionSource<WorkbenchMountResult>? MountCompletion;
        public int SettleFrames;
        public int ResizeWaits;
        public bool CaptureArmed;
        public bool IsMountingStory;
    }
}
