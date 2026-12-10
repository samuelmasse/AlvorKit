namespace AlvorKit;

/// <summary>Covers core <see cref="UiTooltip"/> delay, warm handoff, passive targets, occlusion, click suppression, and multi-surface routing.</summary>
[TestClass]
public class UiTooltipTest
{
    /// <summary>Hovering a passive non-selectable node reveals its tooltip after the configured delay and updates live.</summary>
    [TestMethod]
    public void Hover_PassiveNode_ShowsAfterDelayAndHidesOnLeave()
    {
        using var h = new UiTestHarness();
        Node(h.Ui, out var label)
            .SizeRelativeV((0, 0))
            .SizeV((120, 24))
            .TooltipV("Frame Timing\nAverage over 180 frames.")
            .TooltipColorV((0.2f, 0.8f, 0.4f, 1f));

        h.MoveMouse((40, 12));
        h.Host.RaiseUpdate(0.20);
        Assert.IsFalse(h.Runtime.Tooltip.IsVisible);
        Assert.AreEqual(label, h.Runtime.Tooltip.Target);

        h.Host.RaiseUpdate(0.20);
        Assert.IsTrue(h.Runtime.Tooltip.IsVisible);
        Assert.AreEqual("Frame Timing", UiTooltip.SliceLine(h.Runtime.Tooltip.Text, 0).ToString());
        Assert.AreEqual("Average over 180 frames.", UiTooltip.SliceLine(h.Runtime.Tooltip.Text, 1).ToString());
        Assert.AreEqual("", UiTooltip.SliceLine(h.Runtime.Tooltip.Text, 2).ToString());
        Assert.AreEqual(new Vec4(0.2f, 0.8f, 0.4f, 1f), h.Runtime.Tooltip.Color);

        h.MoveMouse((300, 300));
        h.Host.RaiseUpdate(0.016);
        Assert.IsFalse(h.Runtime.Tooltip.IsVisible);
    }

    /// <summary>Moving from an active tooltip to a sibling within the warm window shows the next tooltip immediately.</summary>
    [TestMethod]
    public void WarmHandoff_BetweenSiblings_ShowsImmediately()
    {
        using var h = new UiTestHarness();
        Node(h.Ui)
            .SizeRelativeV((0, 0))
            .OffsetV((0, 0))
            .SizeV((80, 24))
            .TooltipV("First");
        Node(h.Ui)
            .SizeRelativeV((0, 0))
            .OffsetV((100, 0))
            .SizeV((80, 24))
            .TooltipV("Second");

        h.MoveMouse((20, 12));
        h.Host.RaiseUpdate(0.016);
        h.Host.RaiseUpdate(0.40);
        Assert.IsTrue(h.Runtime.Tooltip.IsVisible);
        Assert.AreEqual("First", h.Runtime.Tooltip.Text.ToString());

        h.MoveMouse((90, 12));
        h.Host.RaiseUpdate(0.05);
        Assert.IsFalse(h.Runtime.Tooltip.IsVisible);

        h.MoveMouse((120, 12));
        h.Host.RaiseUpdate(0.016);
        Assert.IsTrue(h.Runtime.Tooltip.IsVisible);
        Assert.AreEqual("Second", h.Runtime.Tooltip.Text.ToString());
    }

    /// <summary>An overlapping selectable panel blocks tooltips on covered siblings and lower surfaces.</summary>
    [TestMethod]
    public void Occlusion_SelectableOverlayBlocksCoveredTooltip()
    {
        using var h = new UiTestHarness();
        Node(h.Ui)
            .SizeRelativeV((0, 0))
            .SizeV((100, 100))
            .TooltipV("Hidden Behind Panel");

        var overlay = h.Surfaces.Create(1f, 10f);
        Node(overlay.Root)
            .SizeRelativeV((0, 0))
            .SizeV((100, 100))
            .IsSelectableV(true);

        h.Runtime.Tooltip.ShowDelaySeconds = 0.0;
        h.MoveMouse((50, 50));
        h.Host.RaiseUpdate(0.016);
        Assert.IsFalse(h.Runtime.Tooltip.IsVisible);
    }

    /// <summary>Clicking a hovered button hides its tooltip and suppresses re-showing until the pointer moves away.</summary>
    [TestMethod]
    public void Press_HidesTooltipAndSuppressesUntilTargetChanges()
    {
        using var h = new UiTestHarness();
        Node(h.Ui)
            .SizeRelativeV((0, 0))
            .SizeV((100, 30))
            .IsSelectableV(true)
            .TooltipV("Action Button");

        h.Runtime.Tooltip.ShowDelaySeconds = 0.0;
        h.MoveMouse((50, 15));
        h.Host.RaiseUpdate(0.016);
        Assert.IsTrue(h.Runtime.Tooltip.IsVisible);

        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Host.RaiseUpdate(0.016);
        Assert.IsFalse(h.Runtime.Tooltip.IsVisible);

        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Host.RaiseUpdate(0.50);
        Assert.IsFalse(h.Runtime.Tooltip.IsVisible);

        h.MoveMouse((200, 200));
        h.Host.RaiseUpdate(0.016);
        h.MoveMouse((50, 15));
        h.Host.RaiseUpdate(0.016);
        Assert.IsTrue(h.Runtime.Tooltip.IsVisible);
    }

    /// <summary>Tooltip targeting across higher-order scaled surfaces tracks the owning surface and physical client coordinates.</summary>
    [TestMethod]
    public void MultiSurface_TracksOwningSurfaceAndClientPosition()
    {
        using var h = new UiTestHarness();
        var overlay = h.Surfaces.Create(2f, 50f);
        Node(overlay.Root, out var pill)
            .SizeRelativeV((0, 0))
            .OffsetV((10, 10))
            .SizeV((40, 20))
            .IsSelectableV(true)
            .TooltipV("Scaled Pill");

        h.Runtime.Tooltip.ShowDelaySeconds = 0.0;
        h.MoveMouse((60, 40));
        h.Host.RaiseUpdate(0.016);

        Assert.IsTrue(h.Runtime.Tooltip.IsVisible);
        Assert.AreEqual(pill, h.Runtime.Tooltip.Target);
        Assert.AreEqual(overlay, h.Runtime.Tooltip.TargetSurface);
        Assert.AreEqual(new Vec2(60, 40), h.Runtime.Tooltip.ClientPosition);
        Assert.AreEqual("Scaled Pill", h.Runtime.Tooltip.Text.ToString());
    }
}
