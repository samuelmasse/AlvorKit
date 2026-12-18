namespace AlvorKit;

/// <summary>Verifies PerfOverlay InputActions migration and composable BlendControlsMenu widgets.</summary>
[TestClass]
public class BlendControlsAndPerfTest
{
    /// <summary>PerfOverlay cycles via Engine.PerfOverlay, updates its badge live when rebound, and yields during FPS cap edit.</summary>
    [TestMethod]
    public void PerfOverlay_UsesRebindableActionAndLeasesTextEntryDuringCapEdit()
    {
        using var h = new BlendTestHarness();
        h.Root.With(new RootInputPrompts(h.Actions));
        h.Root.With(new RootPerf());
        new PerfOverlaySetup().Apply(h.Root);

        var perf = h.Root.Get<RootPerf>();
        var presenter = h.Root.Get<PerfOverlayPresenter>();
        var windowState = h.Root.Get<PerfOverlayWindowState>();
        var script = h.Root.Get<PerfOverlayScript>();
        script.Load();
        h.Tick();

        Assert.AreEqual(PerfOverlayMode.Off, perf.Mode);
        StringAssert.Contains(presenter.SyncBadgeText().ToString(), "F3");

        // Pressing F3 cycles Off -> Micro.
        h.Host.RaiseKeyDown(Keys.F3);
        h.Tick();
        script.Update(0.016);
        h.Host.RaiseKeyUp(Keys.F3);
        h.Tick();
        Assert.AreEqual(PerfOverlayMode.Micro, perf.Mode);

        // Rebind Engine.PerfOverlay to F8 -> badge updates live without allocations and F8 cycles Micro -> Compact.
        h.Actions.SetBindings(PerfOverlayOptions.ActionId, InputBinding.Key(Keys.F8));
        StringAssert.Contains(presenter.SyncBadgeText().ToString(), "F8");

        h.Host.RaiseKeyDown(Keys.F8);
        h.Tick();
        script.Update(0.016);
        h.Host.RaiseKeyUp(Keys.F8);
        h.Tick();
        Assert.AreEqual(PerfOverlayMode.Compact, perf.Mode);

        // Beginning inline FPS cap edit leases TextEntryContext so F8 does not toggle overlay mid-edit.
        windowState.BeginMenuEdit(true, 120);
        Assert.IsTrue(h.Actions.TextEntryContext.IsActive);

        h.Host.RaiseKeyDown(Keys.F8);
        h.Tick();
        script.Update(0.016);
        h.Host.RaiseKeyUp(Keys.F8);
        h.Tick();
        Assert.AreEqual(PerfOverlayMode.Compact, perf.Mode);

        windowState.CancelEdit();
        Assert.IsFalse(h.Actions.TextEntryContext.IsActive);
        script.Unload();
    }

    /// <summary>BlendControlsMenu mounts categories, action rows, and live capture modal wired to ControlsMenuState.</summary>
    [TestMethod]
    public void BlendControlsMenu_MountsRowsAndRebindsThroughCaptureModal()
    {
        using var h = new BlendTestHarness();
        var jump = h.Actions.DefineDigital("Gameplay", "Jump", "Jump", InputBinding.Key(Keys.Space));
        var dash = h.Actions.DefineDigital("Gameplay", "Dash", "Dash", InputBinding.Key(Keys.LeftShift));
        var menuState = new ControlsMenuState(h.Actions);
        var controlsMenu = new BlendControlsMenu(h.Blend, menuState);

        UiSyntax.Node(h.Ui, out var body).SizeRelativeV((1, 1));
        UiSyntax.Node(h.Ui, out var overlay).SizeRelativeV((1, 1));
        controlsMenu.Mount(body, overlay);
        h.Tick();
        h.Draw();

        Assert.IsTrue(menuState.VisibleActions.Any(a => a.Id == jump.Id));
        Assert.IsTrue(menuState.VisibleActions.Any(a => a.Id == dash.Id));

        // Begin rebind on Jump slot 0 and press E -> commits cleanly via menu.Update() inside BlendControlsMenu.
        menuState.BeginRebind(jump.Id, 0, InputCaptureFilter.All);
        Assert.IsTrue(menuState.IsCapturing);
        Assert.IsTrue(h.Actions.RebindCaptureContext.IsActive);
        h.Tick();

        h.Host.RaiseKeyDown(Keys.E);
        h.Tick();
        h.Host.RaiseKeyUp(Keys.E);
        h.Tick();

        Assert.IsFalse(menuState.IsCapturing);
        Assert.AreEqual(InputBinding.Key(Keys.E), jump.Definition.Bindings[0]);

        // Rebinding Dash to E triggers pending conflict -> ResolveSwapConflict swaps E and LeftShift cleanly.
        menuState.BeginRebind(dash.Id, 0, InputCaptureFilter.All);
        h.Tick();
        h.Host.RaiseKeyDown(Keys.E);
        h.Tick();
        h.Host.RaiseKeyUp(Keys.E);
        h.Tick();

        Assert.IsTrue(menuState.HasPendingConflict);
        menuState.ResolveSwapConflict();
        Assert.IsFalse(menuState.HasPendingConflict);
        Assert.AreEqual(InputBinding.Key(Keys.E), dash.Definition.Bindings[0]);
        Assert.AreEqual(InputBinding.Key(Keys.LeftShift), jump.Definition.Bindings[0]);
    }
}
