namespace AlvorKit;

/// <summary>Tests <see cref="UiDragDrop{TPayload}"/> press-drag-release, click-pickup, nested target walks, ghost overlay, and Escape cancel.</summary>
[TestClass]
public class UiDragDropTest
{
    /// <summary>Press-drag-release transfers payload onto a nested target child while keeping the overlay ghost click-through.</summary>
    [TestMethod]
    public void PressDragRelease_OverNestedTargetChild_CompletesDrop()
    {
        using var h = new UiTestHarness();
        var dropped = 0;
        var canceled = 0;

        Node(h.Ui, out var source)
            .SizeRelativeV((0, 0))
            .OffsetV((10, 10))
            .SizeV((80, 40))
            .IsSelectableV(true);

        Node(h.Ui, out var target)
            .SizeRelativeV((0, 0))
            .OffsetV((200, 10))
            .SizeV((100, 60))
            .IsSelectableV(true);
        Node(target, out var nestedChild)
            .SizeRelativeV((1, 1))
            .IsSelectableV(true);

        Node(h.Ui, out var overlay)
            .SizeRelativeV((1, 1));

        var drag = new UiDragDrop<int>(h.Runtime, 5f, false);
        var ghost = drag.MountOverlay(overlay, g => g.Mutate().SizeV((24, 24)));
        drag.BindSource(source, (out int payload) =>
        {
            payload = 42;
            return true;
        });
        drag.BindTarget(target, value => value == 42, value =>
        {
            dropped = value;
            return true;
        });
        drag.SetCancelHandler(value => canceled = value);

        h.MoveMouse((30, 30));
        h.Frame();
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Frame();
        Assert.IsFalse(drag.IsActive);

        // Move past drag threshold -> activates drag and ghost follows pointer.
        h.MoveMouse((45, 30));
        h.Frame();
        Assert.IsTrue(drag.IsActive);
        Assert.AreEqual(42, drag.Payload);
        Assert.IsFalse(ghost.IsDisabledFV.Resolve());
        Assert.IsFalse(ghost.IsSelectableFV.Resolve());

        // Hover over nested child inside target -> parent walk resolves bound target.
        h.MoveMouse((240, 35));
        h.Frame();
        Assert.AreEqual(nestedChild, h.UiMouse.Hovered);
        Assert.AreEqual(target, drag.HoveredTarget);
        Assert.IsTrue(drag.CanDrop);

        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Frame();
        Assert.IsFalse(drag.IsActive);
        Assert.AreEqual(42, dropped);
        Assert.AreEqual(0, canceled);
    }

    /// <summary>Click-pickup mode picks up on click without dragging, drops on the next click, and cancels on Escape.</summary>
    [TestMethod]
    public void ClickPickupAndEscapeCancel_HandleClickDropSwapAndEscape()
    {
        using var h = new UiTestHarness();
        var dropped = "";
        var canceled = "";

        Node(h.Ui, out var slotA)
            .SizeRelativeV((0, 0))
            .OffsetV((10, 10))
            .SizeV((60, 60))
            .IsSelectableV(true);
        Node(h.Ui, out var slotB)
            .SizeRelativeV((0, 0))
            .OffsetV((120, 10))
            .SizeV((60, 60))
            .IsSelectableV(true);
        Node(h.Ui, out var overlay)
            .SizeRelativeV((1, 1));

        var drag = new UiDragDrop<string>(h.Runtime, UiDragDropConfig.WithClickPickup(6f));
        drag.MountOverlay(overlay, _ => { });
        drag.BindSource(slotA, (out string payload) =>
        {
            payload = "IronSword";
            return true;
        });
        drag.BindTarget(slotB, _ => true, value =>
        {
            dropped = value;
            drag.BeginPickup("SteelDagger");
            return true;
        });
        drag.SetCancelHandler(value => canceled = value);

        // Quick click on slotA picks up IronSword without dragging.
        h.MoveMouse((30, 30));
        h.Frame();
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Frame();
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Frame();
        Assert.IsTrue(drag.IsActive);
        Assert.AreEqual("IronSword", drag.Payload);

        // Clicking slotB drops IronSword and swaps SteelDagger onto cursor without re-dropping on release.
        h.MoveMouse((140, 30));
        h.Frame();
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Frame();
        Assert.AreEqual("IronSword", dropped);
        Assert.IsTrue(drag.IsActive);
        Assert.AreEqual("SteelDagger", drag.Payload);
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Frame();
        Assert.IsTrue(drag.IsActive);
        Assert.AreEqual("SteelDagger", drag.Payload);

        // Pressing Escape cancels SteelDagger cleanly.
        h.Host.RaiseKeyDown(Keys.Escape);
        h.Frame();
        h.Host.RaiseKeyUp(Keys.Escape);
        h.Frame();
        Assert.IsFalse(drag.IsActive);
        Assert.AreEqual("SteelDagger", canceled);
    }
}
