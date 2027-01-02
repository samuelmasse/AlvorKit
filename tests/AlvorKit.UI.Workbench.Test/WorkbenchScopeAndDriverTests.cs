namespace AlvorKit;

/// <summary>Verifies scope auto-mocking, <see cref="WorkbenchDriver"/>, registries, viewports, and fingerprints.</summary>
[TestClass]
public class WorkbenchScopeAndDriverTests
{
    /// <summary>Proves loose interface/virtual auto-mocking and real service overrides work cleanly with zero profiler.</summary>
    [TestMethod]
    public void ScopeBuilderAutoMocksInterfacesAndRespectsRealServiceOverrides()
    {
        using var builder = new WorkbenchScopeBuilder();
        var realFormatter = new FixedGreetingFormatter("Welcome Explorer");
        builder.Provide<IGreetingFormatter>(realFormatter);

        var telemetry = builder.MockLoose<IStoryTelemetry>();
        Mock.When(() => telemetry.GetCount()).Return(42);

        var menu = builder.Auto<SampleColonistMenu>();
        Assert.AreEqual("Welcome Explorer", menu.ReadBanner());
        Assert.AreEqual(42, menu.ReadCount());
        // Unprovided interface IUnusedAudio was automatically mocked loosely without throwing.
        Assert.AreEqual(0, menu.PlayCue());

        // Same services resolve identically through the isolated InjectorScope.
        var viaScope = builder.Scope.Get<SampleColonistMenu>();
        Assert.AreSame(menu, viaScope);
        Mock.Verify(() => telemetry.GetCount()).Once();
    }

    /// <summary>Proves <see cref="WorkbenchScopeBuilder"/> isolates <see cref="RootUnload"/> and allows overrides.</summary>
    [TestMethod]
    public void ScopeBuilderProvidesIsolatedStoryRootUnloadAndAllowsExplicitOverride()
    {
        var injector = new Injector();
        var root = injector.Scope<RootScope>();
        var pinnedUnload = root.Get<RootUnload>();
        var events = new List<string>();

        using (var builder = new WorkbenchScopeBuilder(root))
        {
            var resolved = builder.Auto<RootUnload>();
            Assert.IsTrue(builder.TryGetProvided<RootUnload>(out var providedUnload));
            Assert.AreSame(builder.Unload, resolved);
            Assert.AreSame(builder.Unload, providedUnload);
            Assert.AreNotSame(pinnedUnload, resolved);

            resolved.Add(() => events.Add("story-unload"));
            builder.ProvideOwned(new CallbackDisposable(() => events.Add("owned-dispose")));
        }

        CollectionAssert.AreEqual(new[] { "story-unload", "owned-dispose" }, events);

        pinnedUnload.Run();
        Assert.AreEqual(2, events.Count);

        var customUnload = new RootUnload();

        using (var overrideBuilder = new WorkbenchScopeBuilder(root))
        {
            overrideBuilder.Provide(customUnload);
            Assert.AreSame(customUnload, overrideBuilder.Auto<RootUnload>());
        }
    }

    /// <summary>Proves <see cref="WorkbenchRoslynAssemblyResolver"/> only handles bundled Roslyn assemblies.</summary>
    [TestMethod]
    public void RoslynAssemblyResolverIgnoresUnrelatedAssembliesAndResolvesBundledCodeAnalysis()
    {
        var ignored = WorkbenchRoslynAssemblyResolver.ResolveRoslynAssembly(
            AssemblyLoadContext.Default, new("NonExistent.Unrelated.Assembly"));
        Assert.IsNull(ignored);

        var satellite = WorkbenchRoslynAssemblyResolver.ResolveRoslynAssembly(
            AssemblyLoadContext.Default, new("Microsoft.CodeAnalysis.resources"));
        Assert.IsNull(satellite);

        var resolved = WorkbenchRoslynAssemblyResolver.ResolveRoslynAssembly(
            AssemblyLoadContext.Default, new("Microsoft.CodeAnalysis"));
        Assert.IsNotNull(resolved);
        Assert.AreEqual("Microsoft.CodeAnalysis", resolved.GetName().Name);
    }

    /// <summary>Proves <see cref="WorkbenchDriver"/> locates and clicks controls by semantic key and emits interaction events.</summary>
    [TestMethod]
    public void DriverClicksControlByUiKeyAndEmitsInteractionEvent()
    {
        using var harness = new HeadlessWorkbenchHarness();
        var clicks = 0;

        Node(harness.Slot)
            .UiKeyV("start-btn")
            .SizeRelativeV((0, 0))
            .OffsetV((40, 40))
            .SizeV((180, 44))
            .ColorV((0.2f, 0.4f, 0.7f, 1f))
            .IsSelectableV(true)
            .IsFocusableV(true)
            .OnClickF(() => clicks++);

        harness.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);

        List<WorkbenchInteractResult> emitted = [];
        var driver = new WorkbenchDriver(harness.Ui, harness.Ui.Default, harness, "Demo/Start", emitted.Add);
        var clickRes = driver.ClickId("start-btn");

        Assert.IsTrue(clickRes.Ok);
        Assert.AreEqual("click-id", clickRes.Action);
        Assert.AreEqual("start-btn", clickRes.UiKey);
        Assert.AreEqual(1, clicks);
        Assert.AreEqual(1, emitted.Count);

        var audit = driver.Audit();
        Assert.AreEqual("Demo/Start", audit.Story);
        Assert.AreEqual(0, audit.ErrorCount);

        var hoverRes = driver.HoverIdAt("start-btn", 0.25f, 0.5f);
        Assert.IsTrue(hoverRes.Ok);
        Assert.AreEqual("hover-id", hoverRes.Action);
        Assert.AreEqual(85f, hoverRes.X, 1f);

        harness.ResetInputState();
        Assert.AreEqual(default, harness.Ui.Focus.Focused);
    }

    /// <summary>Verifies <see cref="WorkbenchDetachedProcess.BuildUnicodeEnvironmentBlock"/> merges and terminates cleanly.</summary>
    [TestMethod]
    public void DetachedProcessEnvironmentBlockMergesOverridesAndDoubleTerminates()
    {
        var baseEnv = new Dictionary<string, string>
        {
            ["PATH"] = @"C:\Windows\System32",
            ["ALVORKIT_AUDIO_SILENT"] = "0",
        };
        var overrides = new Dictionary<string, string>
        {
            ["ALVORKIT_AUDIO_SILENT"] = "1",
            ["DOTNET_MODIFIABLE_ASSEMBLIES"] = "debug",
        };

        var block = WorkbenchDetachedProcess.BuildUnicodeEnvironmentBlock(baseEnv, overrides);
        Assert.IsTrue(block.EndsWith("\0\0", StringComparison.Ordinal));
        var entries = block[..^2].Split('\0');
        CollectionAssert.AreEqual(
            new[]
            {
                "ALVORKIT_AUDIO_SILENT=1",
                "DOTNET_MODIFIABLE_ASSEMBLIES=debug",
                @"PATH=C:\Windows\System32",
            },
            entries);
    }

    /// <summary>Verifies registry glob matching, viewport parsing, and Tier C fingerprint determinism.</summary>
    [TestMethod]
    public void RegistryGlobsViewportSpecsAndBaseFingerprintAreDeterministic()
    {
        var registry = new MenuStoryRegistry();
        registry.Register("Gallery/MainMenu", "Gallery", true, static _ => { });
        registry.Register("NewWorld/Setup", "NewWorld", false, static _ => { });
        registry.Register("WorldGenerating/Progress", "WorldGen", false, static _ => { });

        Assert.AreEqual(1, registry.GetReferenceGallery().Length);
        Assert.AreEqual(2, registry.Match("NewWorld/*,WorldGenerating/*").Length);
        Assert.AreEqual(3, registry.Match("*").Length);

        var vp = WorkbenchViewportSpec.Parse("1920x1080@1.5");
        Assert.AreEqual(1920, vp.Width);
        Assert.AreEqual(1080, vp.Height);
        Assert.AreEqual(1.5f, vp.Scale, 0.001f);
        Assert.AreEqual("1920x1080@1.5", vp.Canonical);

        using var workspace = TempWorkspace.Create("alvor-wb-fp");
        var dllA = Path.Join(workspace.Root, "Base.dll");
        var dllReload = Path.Join(workspace.Root, "Reloadable.Menus.dll");
        File.WriteAllBytes(dllA, [1, 2, 3, 4]);
        File.WriteAllBytes(dllReload, [9, 9, 9]);

        HashSet<string> excluded = [with(StringComparer.OrdinalIgnoreCase)];
        excluded.Add("Reloadable.Menus");

        var fp1 = WorkbenchBaseFingerprint.Compute(workspace.Root, excluded);
        var fp2 = WorkbenchBaseFingerprint.Compute(workspace.Root, excluded);
        Assert.AreEqual(fp1, fp2);

        // Editing an excluded reloadable DLL must NOT invalidate the Tier C base fingerprint.
        File.WriteAllBytes(dllReload, [9, 9, 9, 9, 9]);
        Assert.AreEqual(fp1, WorkbenchBaseFingerprint.Compute(workspace.Root, excluded));

        // Editing a pinned base DLL MUST change the Tier C base fingerprint.
        File.WriteAllBytes(dllA, [1, 2, 3, 4, 5, 6]);
        Assert.AreNotEqual(fp1, WorkbenchBaseFingerprint.Compute(workspace.Root, excluded));
    }

    /// <summary>Formatting interface used to test real service overrides in <see cref="WorkbenchScopeBuilder"/>.</summary>
    public interface IGreetingFormatter
    {
        /// <summary>Returns the formatted greeting string.</summary>
        string Format();
    }

    /// <summary>Telemetry interface mocked loosely with setups in <see cref="WorkbenchScopeBuilder"/>.</summary>
    public interface IStoryTelemetry
    {
        /// <summary>Returns the current count value.</summary>
        int GetCount();
    }

    /// <summary>Unprovided audio interface automatically mocked loosely by <see cref="WorkbenchScopeBuilder.Auto{T}"/>.</summary>
    public interface IUnusedAudio
    {
        /// <summary>Returns an optional played cue identifier.</summary>
        int PlayUiSound();
    }

    /// <summary>Concrete formatter implementation overriding the auto-mock.</summary>
    public class FixedGreetingFormatter(string value) : IGreetingFormatter
    {
        /// <inheritdoc />
        public string Format() => value;
    }

    /// <summary>Sample menu consuming real, explicitly mocked, and auto-mocked collaborators.</summary>
    public class SampleColonistMenu(
        IGreetingFormatter formatter,
        IStoryTelemetry telemetry,
        IUnusedAudio audio)
    {
        /// <summary>Reads the greeting banner.</summary>
        public string ReadBanner() => formatter.Format();

        /// <summary>Reads the telemetry count.</summary>
        public int ReadCount() => telemetry.GetCount();

        /// <summary>Invokes the unprovided loosely mocked audio dependency.</summary>
        public int PlayCue() => audio.PlayUiSound();
    }

    private class CallbackDisposable(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
