namespace AlvorKit;

/// <summary>Verifies collectible <see cref="AssemblyLoadContext"/> GC unloading across 20 reloads and Tier A/B reload behavior.</summary>
[TestClass]
public class WorkbenchReloadGcTests
{
    /// <summary>Compiles and reloads a synthetic story assembly 20 consecutive times and asserts prior ALCs GC-unload cleanly.</summary>
    [TestMethod]
    public void TwentyConsecutiveCollectibleReloadsUnloadCleanly()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-gc20");
        using var harness = new HeadlessWorkbenchHarness();
        var storyFile = Path.Join(workspace.Root, "SyntheticStorySet.cs");

        var project = new WorkbenchReloadableProject(
            "SyntheticGcStories",
            workspace.Root,
            ["System", "AlvorKit"],
            ["AlvorKit.UiSyntax"],
            []);

        using var compiler = new WorkbenchCompiler([project], false);
        using var loader = new WorkbenchStoryLoader();
        var fixtures = new WorkbenchFixtures();
        double totalWarmMs = 0;

        for (var gen = 1; gen <= 20; gen++)
        {
            WriteStoryGeneration(storyFile, gen);
            var bundle = compiler.Compile([]);
            Assert.IsTrue(bundle.Ok, bundle.Error);
            Assert.AreEqual("CollectibleAlc", bundle.Tier);

            if (gen > 1)
                totalWarmMs += bundle.DurationMs;

            var loadedGen = loader.Swap(bundle, harness.ClearSlot);
            Assert.AreEqual(gen, loadedGen);

            MountAndVerifyGeneration(loader, harness, fixtures, gen);
        }

        harness.ClearSlot();
        Assert.AreEqual(19, loader.UnloadedContexts.Count);

        for (var attempt = 0; attempt < 20 && loader.AliveUnloadedContextCount() > 0; attempt++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
        }

        var remaining = loader.AliveUnloadedContextCount();
        Console.WriteLine(
            $"20-reload GC unload: aliveUnloaded={remaining}/19 avgWarmTierBMs={totalWarmMs / 19.0:0.0}ms");
        Assert.AreEqual(0, remaining, $"Expected all 19 prior collectible ALCs to unload, but {remaining} remained alive.");
    }

    /// <summary>Exercises Tier A EnC eligibility on a single-file method-body edit and verifies clean EnC or warm Tier B reload.</summary>
    [TestMethod]
    public void SingleMethodBodyEditUsesEncOrRoutesCleanlyToWarmTierB()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-enc");
        using var harness = new HeadlessWorkbenchHarness();
        var storyFile = Path.Join(workspace.Root, "MethodEditStory.cs");
        File.WriteAllText(storyFile, BuildMethodEditSource(120), Encoding.UTF8);

        var project = new WorkbenchReloadableProject(
            "SyntheticEncStories",
            workspace.Root,
            ["System", "AlvorKit"],
            ["AlvorKit.UiSyntax"],
            []);

        using var compiler = new WorkbenchCompiler([project], true);
        using var loader = new WorkbenchStoryLoader();
        var fixtures = new WorkbenchFixtures();

        var initial = compiler.CompileOrPatch([], loader.FindLoadedAssembly);
        Assert.IsTrue(initial.Ok, initial.Error);
        loader.Swap(initial, harness.ClearSlot);
        Assert.AreEqual(120f, MountAndReadPanelWidth(loader, harness, fixtures));

        Thread.Sleep(20);
        File.WriteAllText(storyFile, BuildMethodEditSource(240), Encoding.UTF8);

        var editBundle = compiler.CompileOrPatch([], loader.FindLoadedAssembly);
        Assert.IsTrue(editBundle.Ok, editBundle.Error);
        Assert.IsTrue(
            editBundle.Tier is "EnC" or "CollectibleAlc",
            $"Unexpected reload tier '{editBundle.Tier}'.");

        Console.WriteLine(
            $"Single-method edit: tier={editBundle.Tier} encApplied={editBundle.EncApplied} " +
            $"durationMs={editBundle.DurationMs:0.0} note={editBundle.EncNote ?? "(none)"}");

        loader.Swap(editBundle, harness.ClearSlot);
        Assert.AreEqual(240f, MountAndReadPanelWidth(loader, harness, fixtures));
    }

    /// <summary>Proves story <see cref="RootUnload"/> runs on dispose without pinning root or blocking ALC GC.</summary>
    [TestMethod]
    public void CollectibleStoryRootUnloadRunsOnDisposeWithoutPinningRootScopeOrBlockingGcUnload()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-unload-gc");
        using var harness = new HeadlessWorkbenchHarness();
        var storyFile = Path.Join(workspace.Root, "UnloadStorySet.cs");

        var project = new WorkbenchReloadableProject(
            "SyntheticUnloadStories",
            workspace.Root,
            ["System", "AlvorKit"],
            ["AlvorKit.UiSyntax"],
            []);

        var injector = new Injector();
        var root = injector.Scope<RootScope>();
        var pinnedUnload = root.Get<RootUnload>();
        var unloadCount = 0;

        using var compiler = new WorkbenchCompiler([project], false);
        using var loader = new WorkbenchStoryLoader();
        var fixtures = new WorkbenchFixtures();
        fixtures.Set<Action>(() => unloadCount++);

        WriteUnloadStory(storyFile, 1);
        var gen1 = compiler.Compile([]);
        Assert.IsTrue(gen1.Ok, gen1.Error);
        loader.Swap(gen1, harness.ClearSlot);

        MountAndDisposeUnloadStory(loader, harness, root, fixtures, pinnedUnload, () => unloadCount);
        Assert.AreEqual(1, unloadCount, "Per-story RootUnload callback must run when story scope disposes.");

        Thread.Sleep(20);
        WriteUnloadStory(storyFile, 2);
        var gen2 = compiler.Compile([]);
        Assert.IsTrue(gen2.Ok, gen2.Error);
        loader.Swap(gen2, harness.ClearSlot);

        MountAndDisposeUnloadStory(loader, harness, root, fixtures, pinnedUnload, () => unloadCount);
        Assert.AreEqual(2, unloadCount, "Reloaded story's RootUnload callback must also run on disposal.");

        harness.ClearSlot();
        Assert.AreEqual(1, loader.UnloadedContexts.Count);

        for (var attempt = 0; attempt < 20 && loader.AliveUnloadedContextCount() > 0; attempt++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
        }

        Assert.AreEqual(0, loader.AliveUnloadedContextCount(), "Collectible ALC was retained after story RootUnload.");
        GC.KeepAlive(pinnedUnload);

        pinnedUnload.Run();
        Assert.AreEqual(2, unloadCount, "Pinned RootScope.RootUnload must not retain story callbacks.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MountAndDisposeUnloadStory(
        WorkbenchStoryLoader loader,
        HeadlessWorkbenchHarness harness,
        RootScope root,
        WorkbenchFixtures fixtures,
        RootUnload pinnedUnload,
        Func<int> readUnloadCount)
    {
        Assert.IsTrue(loader.Registry.TryGet("Unload/TextureOwner", out var story));
        harness.ClearSlot();

        var before = readUnloadCount();

        using (var builder = new WorkbenchScopeBuilder(root))
        {
            Assert.AreNotSame(pinnedUnload, builder.Unload);
            Assert.AreSame(builder.Unload, builder.Auto<RootUnload>());

            story.Mount(new(harness.Slot, root, builder, fixtures));
            harness.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
            Assert.AreEqual(before, readUnloadCount(), "Unload callback should not fire before scope disposal.");
        }

        Assert.AreEqual(before + 1, readUnloadCount(), "Unload callback should fire during scope disposal.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MountAndVerifyGeneration(
        WorkbenchStoryLoader loader,
        HeadlessWorkbenchHarness harness,
        WorkbenchFixtures fixtures,
        int expectedGen)
    {
        Assert.IsTrue(loader.Registry.TryGet("Synthetic/Card", out var story));
        harness.ClearSlot();

        using var builder = new WorkbenchScopeBuilder();
        var ctx = new WorkbenchStoryContext(harness.Slot, null, builder, fixtures);
        story.Mount(ctx);
        harness.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);

        var capture = WorkbenchUiCapture.Capture(harness.Ui, harness.Ui.Default);
        Assert.IsTrue(BridgeUiLocator.TryFindByKey(capture, $"gen-{expectedGen}", out _));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float MountAndReadPanelWidth(
        WorkbenchStoryLoader loader,
        HeadlessWorkbenchHarness harness,
        WorkbenchFixtures fixtures)
    {
        Assert.IsTrue(loader.Registry.TryGet("Enc/Box", out var story));
        harness.ClearSlot();

        using var builder = new WorkbenchScopeBuilder();
        story.Mount(new(harness.Slot, null, builder, fixtures));
        harness.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);

        var capture = WorkbenchUiCapture.Capture(harness.Ui, harness.Ui.Default);
        Assert.IsTrue(BridgeUiLocator.TryFindByKey(capture, "enc-box", out var located));
        return located.Node.Rect.Size.X;
    }

    private static void WriteStoryGeneration(string path, int gen)
    {
        var source = $$"""
            namespace SyntheticGc;

            public class SyntheticStorySet : AlvorKit.IMenuStorySet
            {
                public void Register(AlvorKit.MenuStoryRegistry registry)
                {
                    registry.Register("Synthetic/Card", "Synthetic", true, ctx =>
                    {
                        Node(ctx.Slot)
                            .UiKeyV("gen-{{gen}}")
                            .SizeRelativeV((0, 0))
                            .SizeV((200 + {{gen}}, 80))
                            .ColorV((0.2f, 0.3f, 0.4f, 1f));
                    });
                }
            }
            """;
        File.WriteAllText(path, source, Encoding.UTF8);
    }

    private static string BuildMethodEditSource(int boxWidth) => $$"""
        namespace SyntheticEnc;

        public static class EncBoxSizer
        {
            public static float ComputeWidth()
            {
                return {{boxWidth}}f;
            }
        }

        public class EncStorySet : AlvorKit.IMenuStorySet
        {
            public void Register(AlvorKit.MenuStoryRegistry registry)
            {
                registry.Register("Enc/Box", "Enc", false, ctx =>
                {
                    var width = EncBoxSizer.ComputeWidth();
                    Node(ctx.Slot)
                        .UiKeyV("enc-box")
                        .SizeRelativeV((0, 0))
                        .SizeV((width, 60f))
                        .ColorV((0.3f, 0.4f, 0.5f, 1f));
                });
            }
        }
        """;

    private static void WriteUnloadStory(string path, int generation)
    {
        var source = $$"""
            namespace SyntheticUnload;

            public class CollectibleTextureOwner
            {
                private readonly System.Action onUnload;
                private int disposedFlag;

                public CollectibleTextureOwner(AlvorKit.RootUnload unload, System.Action onUnload)
                {
                    this.onUnload = onUnload;
                    unload.Add(() =>
                    {
                        disposedFlag = {{generation}};
                        this.onUnload();
                    });
                }

                public int DisposedFlag => disposedFlag;
            }

            public class UnloadStorySet : AlvorKit.IMenuStorySet
            {
                public void Register(AlvorKit.MenuStoryRegistry registry)
                {
                    registry.Register("Unload/TextureOwner", "Unload", false, ctx =>
                    {
                        ctx.Services.Provide(ctx.GetFixture<System.Action>());
                        ctx.Services.Auto<CollectibleTextureOwner>();
                        Node(ctx.Slot)
                            .UiKeyV("unload-gen-{{generation}}")
                            .SizeRelativeV((0, 0))
                            .SizeV((160, 48))
                            .ColorV((0.2f, 0.5f, 0.4f, 1f));
                    });
                }
            }
            """;
        File.WriteAllText(path, source, Encoding.UTF8);
    }
}
