namespace AlvorKit;

/// <summary>Tests UI-aware AlvorSense commands, live event dispatch, JSONL logging, and synthetic pointer helpers.</summary>
[TestClass]
public class AgentWindowUiCommandsTest
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Verifies ui-tree prints the locator tree and forwards --visible-only.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_UiTree_PrintsTreeAndRespectsVisibleOnly()
    {
        var host = CreateAgent();
        var locator = CreateLocator(new(0, 0, 3, "ok", "{}"));
        var sink = new FakeAgentLiveEventSink();
        host.SetUiLocator(locator);
        host.SetLiveEventSink(sink);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.IsTrue(runner.Execute("ui-tree"));
        Assert.AreEqual(false, locator.LastTreeVisibleOnly);
        StringAssert.Contains(output.ToString(), "HiddenPanel");

        output.GetStringBuilder().Clear();
        Assert.IsTrue(runner.Execute("ui-tree --visible-only"));
        Assert.AreEqual(true, locator.LastTreeVisibleOnly);
        StringAssert.Contains(output.ToString(), "Button \"Play\"");
        Assert.IsFalse(output.ToString().Contains("HiddenPanel", StringComparison.Ordinal));
        Assert.AreEqual(2, sink.Events.Count);
        Assert.AreEqual("ui-tree", sink.Events[0].Kind);
        Assert.AreEqual("ui-tree --visible-only", sink.Events[1].Label);
    }

    /// <summary>Verifies click-text resolves center, clicks once, emits events, and supports --exact/--index.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_ClickText_SupportsExactIndexAndMultiWordText()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var mouse = new Mouse(loop);
        var downDuringFirst = false;
        var upDuringSecond = false;
        loop.Update += _ =>
        {
            downDuringFirst |= host.UpdateCount == 1 && mouse.IsMainDown();
            upDuringSecond |= host.UpdateCount == 2 && mouse.IsMainUp();
        };
        var locator = CreateLocator(new(0, 0, 4, "ok", "{}"));
        var sink = new FakeAgentLiveEventSink();
        host.SetUiLocator(locator);
        host.SetLiveEventSink(sink);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.IsTrue(runner.Execute("click-text \"Save\" --exact"));
        Assert.AreEqual("Save", locator.LastTextQuery);
        Assert.IsTrue(locator.LastTextExact);
        Assert.AreEqual(0, locator.LastTextIndex);
        Assert.AreEqual(new Vec2(250, 140), mouse.Position);
        Assert.AreEqual(2, host.UpdateCount);
        Assert.AreEqual(0.032, host.Time, 0.000001);
        Assert.IsTrue(downDuringFirst);
        Assert.IsTrue(upDuringSecond);
        StringAssert.Contains(output.ToString(), "click-text label=\"Save\" key=btn.save kind=Button center=<250 140>");
        Assert.AreEqual(1, sink.Events.Count);
        Assert.AreEqual("click-text", sink.Events[0].Kind);
        Assert.AreEqual("Save", sink.Events[0].Label);
        Assert.AreEqual("Save", sink.Events[0].Query);
        Assert.AreEqual("btn.save", sink.Events[0].UiKey);
        Assert.AreEqual(250f, sink.Events[0].X);
        Assert.AreEqual(140f, sink.Events[0].Y);

        Assert.IsTrue(runner.Execute("click-text Save --index 1"));
        Assert.IsFalse(locator.LastTextExact);
        Assert.AreEqual(1, locator.LastTextIndex);
        Assert.AreEqual(new Vec2(250, 210), mouse.Position);
        Assert.AreEqual("Save & Exit", sink.Events[1].Label);
        Assert.AreEqual("btn.save_exit", sink.Events[1].UiKey);

        Assert.IsTrue(runner.Execute("click-text Save & Exit"));
        Assert.AreEqual("Save & Exit", locator.LastTextQuery);
        Assert.AreEqual(new Vec2(250, 210), mouse.Position);
    }

    /// <summary>Verifies hover-text moves pointer to target center, steps two 0.016 updates, and emits an event.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_HoverText_MovesStepsTwoFramesAndEmitsEvent()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var mouse = new Mouse(loop);
        var pressedAnyFrame = false;
        loop.Update += _ => pressedAnyFrame |= mouse.IsMainDown();
        var locator = CreateLocator(new(0, 0, 4, "ok", "{}"));
        var sink = new FakeAgentLiveEventSink();
        host.SetUiLocator(locator);
        host.SetLiveEventSink(sink);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.IsTrue(runner.Execute("hover-text \"Save\" --index 1"));

        Assert.AreEqual(new Vec2(250, 210), mouse.Position);
        Assert.AreEqual(2, host.UpdateCount);
        Assert.AreEqual(0.032, host.Time, 0.000001);
        Assert.IsFalse(pressedAnyFrame);
        StringAssert.Contains(output.ToString(), "hover-text label=\"Save & Exit\" key=btn.save_exit kind=Button center=<250 210>");
        Assert.AreEqual(1, sink.Events.Count);
        Assert.AreEqual("hover-text", sink.Events[0].Kind);
        Assert.AreEqual("Save & Exit", sink.Events[0].Label);
        Assert.AreEqual("Save", sink.Events[0].Query);
        Assert.AreEqual(250f, sink.Events[0].X);
        Assert.AreEqual(210f, sink.Events[0].Y);
    }

    /// <summary>Verifies click-id resolves by stable UiKey, clicks once, and emits a live event.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_ClickId_ClicksTargetByKeyAndEmitsEvent()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var mouse = new Mouse(loop);
        var locator = CreateLocator(new(0, 0, 4, "ok", "{}"));
        var sink = new FakeAgentLiveEventSink();
        host.SetUiLocator(locator);
        host.SetLiveEventSink(sink);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.IsTrue(runner.Execute("click-id menu.play"));

        Assert.AreEqual("menu.play", locator.LastKeyQuery);
        Assert.AreEqual(new Vec2(120, 60), mouse.Position);
        Assert.AreEqual(2, host.UpdateCount);
        Assert.AreEqual(0.032, host.Time, 0.000001);
        StringAssert.Contains(output.ToString(), "click-id label=\"Play\" key=menu.play kind=Button center=<120 60>");
        Assert.AreEqual(1, sink.Events.Count);
        Assert.AreEqual("click-id", sink.Events[0].Kind);
        Assert.AreEqual("Play", sink.Events[0].Label);
        Assert.AreEqual("menu.play", sink.Events[0].UiKey);
        Assert.AreEqual(120f, sink.Events[0].X);
        Assert.AreEqual(60f, sink.Events[0].Y);
    }

    /// <summary>Verifies ui-audit prints the compact report and fails recoverably only when --fail-on-error is set with errors.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_UiAudit_PrintsCompactReportAndHonorsFailOnError()
    {
        var host = CreateAgent();
        var failingAudit = new AgentUiAuditSummary(2, 1, 14, "audit: 2 errors, 1 warning (14 nodes)", "{\"errors\":2}");
        var locator = CreateLocator(failingAudit);
        var sink = new FakeAgentLiveEventSink();
        host.SetUiLocator(locator);
        host.SetLiveEventSink(sink);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.IsTrue(runner.Execute("ui-audit"));
        StringAssert.Contains(output.ToString(), "audit: 2 errors, 1 warning (14 nodes)");

        output.GetStringBuilder().Clear();
        using var script = new StringReader("""
            ui-audit --fail-on-error
            state
            quit
            """);
        runner.Run(script);

        var text = output.ToString();
        StringAssert.Contains(text, "audit: 2 errors, 1 warning (14 nodes)");
        StringAssert.Contains(
            text,
            AgentWindowCommandRunner.CommandErrorPrefix +
            "UI audit failed with 2 error(s) and 1 warning(s) across 14 node(s).");
        StringAssert.Contains(text, "updates=0");

        var cleanHost = CreateAgent();
        cleanHost.SetUiLocator(CreateLocator(new(0, 1, 5, string.Empty, "{}")));
        using var cleanOutput = new StringWriter(CultureInfo.InvariantCulture);
        var cleanRunner = new AgentWindowCommandRunner(cleanHost, cleanOutput);

        Assert.IsTrue(cleanRunner.Execute("ui-audit --fail-on-error"));
        StringAssert.Contains(cleanOutput.ToString(), "ui-audit nodes=5 errors=0 warnings=1");
    }

    /// <summary>Verifies all UI commands report recoverable command errors without crashing when no locator is registered.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_UiCommandsWithoutLocator_ReportRecoverableErrorsAndContinue()
    {
        var host = CreateAgent();
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("""
            ui-tree
            click-text Play
            hover-text Play
            click-id menu.play
            ui-audit --fail-on-error
            state
            quit
            """);
        var runner = new AgentWindowCommandRunner(host, output);

        runner.Run(input);

        var text = output.ToString();
        var errorCount = text.Split(AgentWindowCommandRunner.CommandErrorPrefix, StringSplitOptions.None).Length - 1;
        Assert.AreEqual(5, errorCount);
        StringAssert.Contains(text, "No UI locator is registered on this agent window host.");
        StringAssert.Contains(text, "updates=0");
    }

    /// <summary>Verifies missing targets and negative indices report recoverable errors while keeping the loop alive.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_UiCommandMissesAndBadIndex_ReportRecoverableErrors()
    {
        var host = CreateAgent();
        host.SetUiLocator(CreateLocator(new(0, 0, 4, "ok", "{}")));
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader("""
            click-text Missing
            click-text Save --index -1
            hover-text Save --index 9
            click-id missing.key
            state
            quit
            """);
        var runner = new AgentWindowCommandRunner(host, output);

        runner.Run(input);

        var text = output.ToString();
        StringAssert.Contains(text, AgentWindowCommandRunner.CommandErrorPrefix + "No UI target matched text \"Missing\"");
        StringAssert.Contains(text, AgentWindowCommandRunner.CommandErrorPrefix + "UI match index must be non-negative.");
        StringAssert.Contains(
            text,
            AgentWindowCommandRunner.CommandErrorPrefix +
            "No UI target matched text \"Save\" (exact=False, index=9).");
        StringAssert.Contains(text, AgentWindowCommandRunner.CommandErrorPrefix + "No UI target matched key \"missing.key\".");
        StringAssert.Contains(text, "updates=0");
    }

    /// <summary>Verifies move, mouse down, updates, screenshot, click, and UI commands append JSONL and forward to the sink.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_LiveEvents_WritesJsonlAndForwardsToSink()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"alvorkit-live-events-{Guid.NewGuid():N}");
        var logPath = Path.Combine(tempDir, "live-events.jsonl");

        try
        {
            var host = CreateAgent();
            host.ConfigureLiveEvents("sess-42", logPath);
            host.SetUiLocator(CreateLocator(new(0, 0, 4, "ok", "{}")));
            var sink = new FakeAgentLiveEventSink();
            host.SetLiveEventSink(sink);
            using var output = new StringWriter(CultureInfo.InvariantCulture);
            var captured = new List<string>();
            var runner = new AgentWindowCommandRunner(host, output, captured.Add);

            var screenshotPath = Path.Combine("out", "frame.png");
            runner.Execute("move 12 34");
            runner.Execute("mouse Left down");
            runner.Execute("updates 3 0.016");
            runner.Execute($"screenshot {screenshotPath}");
            runner.Execute("click-text Play");

            Assert.AreEqual("sess-42", host.SessionId);
            Assert.AreEqual(logPath, host.EventsLogPath);
            Assert.AreEqual(5, sink.Events.Count);
            Assert.IsTrue(File.Exists(logPath));

            var lines = File.ReadAllLines(logPath, Encoding.UTF8);
            Assert.AreEqual(5, lines.Length);
            var parsed = lines.Select(static line => JsonSerializer.Deserialize<AgentLiveEvent>(line, JsonOptions)).ToArray();

            Assert.AreEqual("move", parsed[0].Kind);
            Assert.AreEqual(12f, parsed[0].X);
            Assert.AreEqual(34f, parsed[0].Y);
            Assert.AreEqual("mouse-down", parsed[1].Kind);
            Assert.AreEqual("Left", parsed[1].Label);
            Assert.AreEqual(12f, parsed[1].X);
            Assert.AreEqual(34f, parsed[1].Y);
            Assert.AreEqual("updates", parsed[2].Kind);
            Assert.AreEqual("updates 3 0.016", parsed[2].Label);
            Assert.AreEqual("screenshot", parsed[3].Kind);
            Assert.AreEqual("frame.png", parsed[3].Label);
            Assert.AreEqual(Path.GetFullPath(screenshotPath), parsed[3].Path);
            Assert.AreEqual("click-text", parsed[4].Kind);
            Assert.AreEqual("Play", parsed[4].Label);
            Assert.AreEqual("menu.play", parsed[4].UiKey);
            Assert.AreEqual(120f, parsed[4].X);
            Assert.AreEqual(60f, parsed[4].Y);
            CollectionAssert.AreEqual(sink.Events.ToArray(), parsed);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    /// <summary>Verifies AgentGlfwWindowHost reads ALVORSENSE_SESSION_ID and ALVORSENSE_EVENTS_LOG from environment variables.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_EnvironmentVariables_ConfigureLiveEventsAndHooksCanBeCleared()
    {
        var previousSession = Environment.GetEnvironmentVariable(AgentGlfwWindowHost.SessionIdEnvironmentVariable);
        var previousLog = Environment.GetEnvironmentVariable(AgentGlfwWindowHost.EventsLogEnvironmentVariable);
        var tempDir = Path.Combine(Path.GetTempPath(), $"alvorkit-env-events-{Guid.NewGuid():N}");
        var logPath = Path.Combine(tempDir, "live-events.jsonl");

        try
        {
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.SessionIdEnvironmentVariable, "env-session");
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.EventsLogEnvironmentVariable, logPath);

            var host = CreateAgent();
            Assert.AreEqual("env-session", host.SessionId);
            Assert.AreEqual(logPath, host.EventsLogPath);

            var locator = CreateLocator(new(0, 0, 1, "ok", "{}"));
            var sink = new FakeAgentLiveEventSink();
            host.SetUiLocator(locator);
            host.SetLiveEventSink(sink);
            Assert.AreSame(locator, host.UiLocator);
            Assert.AreSame(sink, host.LiveEventSink);

            host.PublishLiveEvent(new("custom", "hello", null, "k1", 5f, 6f, null, DateTimeOffset.UtcNow));
            Assert.AreEqual(1, sink.Events.Count);
            Assert.AreEqual(1, File.ReadAllLines(logPath, Encoding.UTF8).Length);

            host.SetUiLocator(null);
            host.SetLiveEventSink(null);
            Assert.IsNull(host.UiLocator);
            Assert.IsNull(host.LiveEventSink);

            host.PublishLiveEvent(new("custom", "after-clear", null, null, null, null, null, DateTimeOffset.UtcNow));
            Assert.AreEqual(1, sink.Events.Count);
            Assert.AreEqual(2, File.ReadAllLines(logPath, Encoding.UTF8).Length);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.SessionIdEnvironmentVariable, previousSession);
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.EventsLogEnvironmentVariable, previousLog);

            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    /// <summary>Verifies public MovePointer, ClickPointer, HoverPointer, and DragPointer helpers drive deterministic input.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_SyntheticPointerHelpers_DriveDeterministicInput()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var mouse = new Mouse(loop);
        var sawClickDown = false;
        loop.Update += _ => sawClickDown |= mouse.IsMainDown();

        host.MovePointer((15, 25));
        Assert.AreEqual(new Vec2(15, 25), mouse.Position);

        host.ClickPointer((40, 50));
        Assert.AreEqual(new Vec2(40, 50), mouse.Position);
        Assert.AreEqual(2, host.UpdateCount);
        Assert.IsTrue(sawClickDown);
        Assert.IsTrue(mouse.IsMainUp());

        host.HoverPointer((70, 80));
        Assert.AreEqual(new Vec2(70, 80), mouse.Position);
        Assert.AreEqual(4, host.UpdateCount);

        host.DragPointer((10, 10), (30, 50), 2, 0.01);
        Assert.AreEqual(new Vec2(30, 50), mouse.Position);
        Assert.AreEqual(7, host.UpdateCount);
        Assert.IsTrue(mouse.IsMainUp());
    }

    /// <summary>Verifies public synthetic pointer helpers reserve and release native input cleanly on a live host.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_LiveHostSyntheticPointerHelpers_IsolateNativeInput()
    {
        var previous = Environment.GetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, null);
            var size = new Vec2u(320, 240);
            var glfw = new WindowingTestGlfw(size);
            IFramebufferCapture capture = new DelegateFramebufferCapture(static s => new byte[(int)s.X * (int)s.Y * 4]);
            using var host = new AgentGlfwWindowHost(glfw, glfw.Window, capture);
            var loop = new WindowLoop(host);
            var mouse = new Mouse(loop);
            var sawReserved = false;
            loop.Update += _ => sawReserved |= host.IsInputReserved;

            host.ClickPointer((60, 70));
            host.HoverPointer((90, 100));

            Assert.IsTrue(sawReserved);
            Assert.IsFalse(host.IsInputReserved);
            Assert.AreEqual(new Vec2(90, 100), mouse.Position);
            Assert.AreEqual(0, glfw.SetCursorPosCalls);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, previous);
        }
    }

    /// <summary>Verifies generated command help advertises all five UI-aware commands.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_Help_IncludesUiCommands()
    {
        var host = CreateAgent();
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.IsTrue(runner.Execute("help"));

        var text = output.ToString();
        StringAssert.Contains(text, "ui-tree");
        StringAssert.Contains(text, "click-text");
        StringAssert.Contains(text, "hover-text");
        StringAssert.Contains(text, "click-id");
        StringAssert.Contains(text, "ui-audit");
    }

    private static AgentGlfwWindowHost CreateAgent()
    {
        var size = new Vec2u(800, 600);
        var glfw = new WindowingTestGlfw(size);
        IFramebufferCapture capture = new DelegateFramebufferCapture(static s => new byte[(int)s.X * (int)s.Y * 4]);
        return new(glfw, glfw.Window, capture, size);
    }

    private static FakeAgentUiLocator CreateLocator(AgentUiAuditSummary audit)
    {
        AgentUiTarget[] targets =
        [
            new("Play", "menu.play", new(120, 60), new(new Vec2(80, 40), new Vec2(160, 80)), "Button"),
            new("Save", "btn.save", new(250, 140), new(new Vec2(200, 120), new Vec2(300, 160)), "Button"),
            new("Save & Exit", "btn.save_exit", new(250, 210), new(new Vec2(180, 190), new Vec2(320, 230)), "Button")
        ];
        const string fullTree = """
            Root
              Button "Play" [menu.play]
              HiddenPanel (hidden)
            """;
        const string visibleTree = """
            Root
              Button "Play" [menu.play]
            """;
        return new(targets, fullTree, visibleTree, audit);
    }
}
