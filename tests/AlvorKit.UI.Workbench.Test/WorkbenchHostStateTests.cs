namespace AlvorKit;

/// <summary>Verifies <see cref="WorkbenchHostState"/> error surfacing, UTC timestamps, and CLI reporting.</summary>
[TestClass]
public class WorkbenchHostStateTests
{
    /// <summary>Proves failed initial reload surfaces its error on verify/gallery with UTC timestamps.</summary>
    [TestMethod]
    public void FailedInitialReloadSurfacesErrorInVerifyAndGalleryWithUtcTimestamps()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-host-err");
        var storyFile = Path.Join(workspace.Root, "BrokenStorySet.cs");
        var fakeCsproj = Path.Join(workspace.Root, "BrokenStories.csproj");
        File.WriteAllText(fakeCsproj, "<Project Sdk=\"Microsoft.NET.Sdk\" />", Encoding.UTF8);
        File.WriteAllText(storyFile, "namespace BrokenDemo; public class Broken { int x = ; }", Encoding.UTF8);

        var project = new WorkbenchReloadableProject(
            "BrokenStories", workspace.Root, ["System", "AlvorKit"], ["AlvorKit.UiSyntax"], []);

        using var host = new HeadlessHostStateFixture(workspace.Root, fakeCsproj, project);
        host.State.Load();

        try
        {
            var before = DateTimeOffset.UtcNow.AddSeconds(-2);

            var galleryResult = host.RunOnBackend(() => host.State.RunGallery(null, null));
            Assert.IsFalse(galleryResult.Ok);
            Assert.AreEqual(0, galleryResult.TotalTiles);
            StringAssert.Contains(galleryResult.Error ?? "", "BrokenStories");
            AssertUtcTimestamp(galleryResult.TimestampUtc, before);

            var verifyResult = host.RunOnBackend(() => host.State.Verify(new(null, null, null, null, null, null)));
            Assert.IsFalse(verifyResult.Ok);
            Assert.AreEqual(0, verifyResult.TotalTiles);
            StringAssert.Contains(verifyResult.Error ?? "", "BrokenStories");
            AssertUtcTimestamp(verifyResult.TimestampUtc, before);

            var failedReload = host.RunOnBackend(() => host.State.Reload(null));
            Assert.IsFalse(failedReload.Ok);
            StringAssert.Contains(failedReload.Error ?? "", "BrokenStories");
            AssertUtcTimestamp(failedReload.TimestampUtc, before);

            using var galleryStderr = new StringWriter();
            Assert.AreEqual(1, WorkbenchCli.ReportVerifyOutcome(galleryResult, true, galleryStderr));
            StringAssert.Contains(galleryStderr.ToString(), "BrokenStories");

            using var verifyStderr = new StringWriter();
            Assert.AreEqual(1, WorkbenchCli.ReportVerifyOutcome(verifyResult, false, verifyStderr));
            StringAssert.Contains(verifyStderr.ToString(), "BrokenStories");

            Thread.Sleep(20);
            File.WriteAllText(storyFile, """
                namespace BrokenDemo;

                public class FixedStorySet : AlvorKit.IMenuStorySet
                {
                    public void Register(AlvorKit.MenuStoryRegistry registry)
                    {
                        registry.Register("Gallery/Fixed", "Gallery", true, ctx =>
                        {
                            Node(ctx.Slot)
                                .UiKeyV("fixed-card")
                                .SizeRelativeV((0, 0))
                                .SizeV((240, 80))
                                .ColorV((0.2f, 0.5f, 0.3f, 1f));
                        });
                    }
                }
                """, Encoding.UTF8);

            var fixedReload = host.RunOnBackend(() => host.State.Reload(null));
            Assert.IsTrue(fixedReload.Ok, fixedReload.Error);
            Assert.IsNull(fixedReload.Error);
            AssertUtcTimestamp(fixedReload.TimestampUtc, before);

            var passedGallery = host.RunOnBackend(() => host.State.RunGallery(["1280x720@1"], null));
            Assert.IsTrue(passedGallery.Ok, passedGallery.Error);
            Assert.AreEqual(1, passedGallery.TotalTiles);
            Assert.AreEqual(0, passedGallery.ErrorCount);
            Assert.IsNull(passedGallery.Error);
            AssertUtcTimestamp(passedGallery.TimestampUtc, before);

            using var okStderr = new StringWriter();
            Assert.AreEqual(0, WorkbenchCli.ReportVerifyOutcome(passedGallery, true, okStderr));
            Assert.AreEqual(string.Empty, okStderr.ToString());
        }
        finally
        {
            host.State.Unload();
        }
    }

    private static void AssertUtcTimestamp(DateTimeOffset actual, DateTimeOffset lowerBound)
    {
        Assert.AreNotEqual(default, actual);
        Assert.AreEqual(TimeSpan.Zero, actual.Offset);
        Assert.IsTrue(actual >= lowerBound, $"Expected timestamp {actual:O} >= {lowerBound:O}.");
        var upperBound = DateTimeOffset.UtcNow.AddSeconds(5);
        Assert.IsTrue(actual <= upperBound, $"Timestamp {actual:O} was too far in the future.");
    }

    private class HeadlessHostStateFixture : IDisposable
    {
        private readonly HeadlessWindowHost windowHost = new();
        private readonly HeadlessGraphicsBackend graphics = new();
        private readonly WindowLoop window;
        private readonly SpriteBatch batch;
        private readonly RootUnload rootUnload = new();
        private readonly WorkbenchHostState state;

        internal WorkbenchHostState State => state;

        internal HeadlessHostStateFixture(string workspaceRoot, string csprojPath, WorkbenchReloadableProject project)
        {
            MockDynamic.Enable();
            var injector = new Injector();
            var root = injector.Scope<RootScope>();

            window = new(windowHost);
            batch = new(graphics);
            var screen = new RootScreen(window);
            var scale = new RootScale(screen);
            var keyboard = new RootKeyboard(window);
            var mouse = new RootMouse(window);
            var input = new RootInput(window);
            var actions = new RootInputActions(window);
            var canvas = new RootCanvas(window);
            var sprites = new RootSprites(batch);
            var ui = new RootUi(canvas, keyboard, mouse, input, actions, sprites, scale, rootUnload);
            var backbuffer = new RootBackbuffer(Mock.CreateLoose<IGraphicsSession>());
            var blend = Mock.CreateLoose<RootBlendUi>();
            var capture = new BlankFramebufferCapture();
            var spec = new WorkbenchAppSpec
            {
                Name = "HostStateTest",
                EntryStoryProjectPath = csprojPath,
                RepoRoot = workspaceRoot,
                ReloadableProjects = [project],
                CreateGraphicsHost = static () => throw new NotSupportedException(),
                Port = 0,
                PortCount = 1,
                ManifestDirectory = workspaceRoot,
                IdleTimeout = TimeSpan.Zero,
                AttemptEnc = false,
            };

            state = new(
                root, backbuffer, ui, scale, blend, keyboard, mouse, actions, window, windowHost, capture,
                new(spec, false, null, null));
        }

        internal T RunOnBackend<T>(Func<T> call)
        {
            var task = Task.Run(call);
            var start = Stopwatch.GetTimestamp();

            while (!task.IsCompleted)
            {
                if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(15))
                    Assert.Fail("Timed out pumping headless WorkbenchHostState frame loop.");

                state.Update(WorkbenchDriver.DefaultDeltaSeconds);
                windowHost.RaiseUpdate(WorkbenchDriver.DefaultDeltaSeconds);
                windowHost.RaiseRender(WorkbenchDriver.DefaultDeltaSeconds);
                Thread.Sleep(1);
            }

            return task.GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            rootUnload.Run();
            batch.Dispose();
            graphics.Dispose();
        }
    }

    private class BlankFramebufferCapture : IFramebufferCapture
    {
        public byte[] CaptureRgba(Vec2u size) => new byte[(int)(size.X * size.Y * 4)];
    }
}
