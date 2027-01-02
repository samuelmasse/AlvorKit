namespace AlvorKit;

/// <summary>Verifies AlvorBridge CLI parsing and live execution for <c>ui-tree</c>, <c>ui-audit</c>, and semantic interactions.</summary>
[TestClass]
public class BridgeCliUiCommandTests
{
    /// <summary>Verifies CLI argument parsing succeeds for all new UI commands and options.</summary>
    [TestMethod]
    public void CliParsesUiTreeAuditAndSemanticInteractionCommands()
    {
        var root = Program.BuildRootCommand();

        Assert.AreEqual(0, root.Parse(["ui-tree", "--visible-only", "--scope", "Root"]).Errors.Count);
        Assert.AreEqual(0, root.Parse(["ui-audit", "--fail-on-error", "--scope", "Root"]).Errors.Count);
        Assert.AreEqual(0, root.Parse(["click-text", "Play", "--exact", "--index", "1", "--scope", "Root"]).Errors.Count);
        Assert.AreEqual(0, root.Parse(["hover-text", "Options", "--index", "0"]).Errors.Count);
        Assert.AreEqual(0, root.Parse(["click-id", "play-btn", "--session", "Demo"]).Errors.Count);
    }

    /// <summary>Verifies <c>ui-audit --fail-on-error</c> returns non-zero when errors exist and zero when clean.</summary>
    [TestMethod]
    public async Task UiAuditCommandHonorsFailOnErrorExitCode()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-cli-audit");
        var rootScope = new Injector().Scope<EvalTestRootScope>();
        var graph = new InjectorScopeGraph(rootScope, "CliAuditApp");
        var auditor = new ToggleUiAuditor();

        using var host = new BridgeHost(graph, new("CliAuditApp", 0, workspace.Root));
        host.AddUiAuditor(auditor);
        host.Start();

        var rootCmd = Program.BuildRootCommand();
        auditor.Report = new(
            "1280x720@1.0",
            "StoryA",
            1,
            0,
            10,
            [
                new(
                    BridgeUiAuditCode.TextClippedX,
                    BridgeUiAuditSeverity.Error,
                    "Default/play-btn",
                    "play-btn",
                    42,
                    new(200f, 16f),
                    new(100f, 16f),
                    [0f, 0f, 100f, 16f],
                    [0f, 0f, 100f, 16f])
            ]);

        var failExit = await rootCmd.Parse(["ui-audit", "--fail-on-error", "--discovery-dir", workspace.Root]).InvokeAsync();
        Assert.AreEqual(1, failExit);

        var allowExit = await rootCmd.Parse(["ui-audit", "--discovery-dir", workspace.Root]).InvokeAsync();
        Assert.AreEqual(0, allowExit);

        auditor.Report = new("1280x720@1.0", "StoryA", 0, 1, 10, []);
        var cleanExit = await rootCmd.Parse(["ui-audit", "--fail-on-error", "--discovery-dir", workspace.Root]).InvokeAsync();
        Assert.AreEqual(0, cleanExit);
    }

    /// <summary>Verifies <c>ui-tree</c>, <c>click-text</c>, <c>hover-text</c>, and <c>click-id</c> execute against a host.</summary>
    [TestMethod]
    public async Task UiTreeAndSemanticInteractionCommandsExecuteAgainstLiveHost()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-cli-ui");
        var rootScope = new Injector().Scope<EvalTestRootScope>();
        var graph = new InjectorScopeGraph(rootScope, "CliUiApp");
        using var arena = new EntArena();
        var rootEnt = arena.Alloc();
        var btnEnt = arena.Alloc();
        var driver = new CliTestInputDriver();

        using var host = new BridgeHost(graph, new("CliUiApp", 0, workspace.Root));
        host.AddUiView(new CliTestUiView(rootScope, rootEnt, btnEnt));
        host.SetUiInputDriver(driver);
        host.Start();

        var rootCmd = Program.BuildRootCommand();

        Assert.AreEqual(0, await rootCmd.Parse(["ui-tree", "--visible-only", "--discovery-dir", workspace.Root]).InvokeAsync());
        Assert.AreEqual(
            0,
            await rootCmd.Parse(["click-text", "Start", "--exact", "--index", "0", "--discovery-dir", workspace.Root]).InvokeAsync());
        Assert.AreEqual(new Vec2(150f, 116f), driver.LastClick);

        Assert.AreEqual(
            0,
            await rootCmd.Parse(["hover-text", "Start", "--discovery-dir", workspace.Root]).InvokeAsync());
        Assert.AreEqual(new Vec2(150f, 116f), driver.LastHover);

        driver.Reset();
        Assert.AreEqual(
            0,
            await rootCmd.Parse(["click-id", "start-btn", "--discovery-dir", workspace.Root]).InvokeAsync());
        Assert.AreEqual(new Vec2(150f, 116f), driver.LastClick);
    }

    private class ToggleUiAuditor : IBridgeUiAuditor
    {
        private BridgeUiAuditReport report = new("1280x720@1.0", "", 0, 0, 0, []);

        internal BridgeUiAuditReport Report
        {
            get => report;
            set => report = value;
        }

        public bool TryAuditUi(InjectorScope scope, out BridgeUiAuditReport result)
        {
            result = report;
            return true;
        }
    }

    private class CliTestUiView(InjectorScope owner, Ent rootEnt, Ent btnEnt) : IBridgeUiView
    {
        public bool HasUi(InjectorScope scope) => ReferenceEquals(scope, owner);

        public bool TryCaptureUi(InjectorScope scope, out BridgeUiCapture capture)
        {
            if (!ReferenceEquals(scope, owner))
            {
                capture = default;
                return false;
            }

            var nodes = new BridgeUiNodeCapture[]
            {
                new(rootEnt, null, 0, 0, "Default", "Root", null, new(Vec2.Zero, new(1280f, 720f)),
                    new(Vec2.Zero, new(1280f, 720f)), Vec4.Zero, Vec4.Zero, Vec4.Zero, null, null, [], 1, null),
                new(btnEnt, rootEnt, 1, 1, "\"Start\"", "Button", "Start", new(new(100f, 100f), new(200f, 132f)),
                    new(new(100f, 100f), new(200f, 132f)), Vec4.Zero, Vec4.Zero, Vec4.One, null, null, ["interactive"], 0, "start-btn"),
            };
            var surface = new BridgeUiSurfaceCapture(
                "Default", 0f, 1f, new(Vec2.Zero, new(1280f, 720f)), new(1280f, 720f), "UiRoot", "AlvorKit.UiRoot", nodes);
            capture = new(1280, 720, null, [surface]);
            return true;
        }
    }

    private class CliTestInputDriver : IBridgeUiInputDriver
    {
        private Vec2 lastClick;
        private Vec2 lastHover;

        internal Vec2 LastClick => lastClick;
        internal Vec2 LastHover => lastHover;

        internal void Reset()
        {
            lastClick = Vec2.Zero;
            lastHover = Vec2.Zero;
        }

        public bool TryHover(Vec2 screenPosition, out string? error)
        {
            lastHover = screenPosition;
            error = null;
            return true;
        }

        public bool TryClick(Vec2 screenPosition, out string? error)
        {
            lastClick = screenPosition;
            error = null;
            return true;
        }
    }
}
