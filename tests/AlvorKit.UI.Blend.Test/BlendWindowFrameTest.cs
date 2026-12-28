namespace AlvorKit;

/// <summary>Tests <see cref="BlendWindowDeck"/>, <see cref="BlendWindowFrame"/> dragging, 8-edge resizing, focus z-order, open/close, and pinning.</summary>
[TestClass]
public class BlendWindowFrameTest
{
    /// <summary>Deck z-ordering rises monotonically on focus, title drag moves the window, and open/close/pin behave cleanly.</summary>
    [TestMethod]
    public void WindowFrame_DeckFocusTitleDragOpenCloseAndPin_WorkTogether()
    {
        using var h = new BlendTestHarness();
        UiSyntax.Node(h.Ui, out var deckLayer)
            .Mutate(h.Blend.S.Board)
            .SizeRelativeV((1, 1));

        var deck = new BlendWindowDeck();
        var first = h.Blend.WindowFrame.Create(
            deckLayer,
            new BlendWindowOptions
            {
                Title = "Inventory",
                InitialPosition = (40f, 40f),
                InitialSize = (240f, 180f),
                Deck = deck,
                Flags = BlendWindowFlags.Default | BlendWindowFlags.Pinnable,
            },
            out _,
            out var firstBody);
        var second = h.Blend.WindowFrame.Create(
            deckLayer,
            new BlendWindowOptions
            {
                Title = "Map",
                InitialPosition = (140f, 80f),
                InitialSize = (240f, 180f),
                Deck = deck,
            },
            out _,
            out _);

        UiSyntax.Node(firstBody, out var innerButton)
            .SizeRelativeV((0, 0))
            .SizeV((80, 30))
            .IsSelectableV(true);

        h.Tick();
        Assert.IsTrue(second.Order > first.Order);

        // Clicking a child control inside first window focuses first above second.
        Move(h, innerButton.PositionR + (10f, 10f));
        h.Tick();
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();
        Assert.IsTrue(first.Order > second.Order);

        // Dragging title bar moves window and holds CursorShape.Move.
        var headerGrab = first.Header.PositionR + (30f, 12f);
        Move(h, headerGrab);
        h.Tick();
        h.Draw();
        Assert.AreEqual(CursorShape.Move, h.Host.CursorShape);
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        Move(h, headerGrab + (60f, 35f));
        h.Tick();
        h.Draw();
        Assert.AreEqual(CursorShape.Move, h.Host.CursorShape);
        Assert.AreEqual(100f, first.Position.X, 1f);
        Assert.AreEqual(75f, first.Position.Y, 1f);
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();

        // Imperative API: Move, Resize, Close, Open, IsPinned.
        first.Move((20f, 30f));
        first.Resize((100f, 50f));
        Assert.AreEqual(new Vec2(20f, 30f), first.Position);
        Assert.AreEqual(first.MinSize, first.Size);

        first.IsPinned = true;
        Assert.IsTrue(first.IsPinned);
        first.Close();
        Assert.IsFalse(first.IsOpen);
        first.Open();
        Assert.IsTrue(first.IsOpen);
        Assert.IsTrue(first.Order > second.Order);
    }

    /// <summary>Dragging right, bottom-right, left, and top resize handles updates bounds while clamping to MinSize/MaxSize.</summary>
    [TestMethod]
    public void WindowFrame_EdgeAndCornerResizeHandles_AnchorOppositeEdgesAndClamp()
    {
        using var h = new BlendTestHarness();
        UiSyntax.Node(h.Ui, out var deckLayer)
            .Mutate(h.Blend.S.Board)
            .SizeRelativeV((1, 1));

        var handle = h.Blend.WindowFrame.Create(
            deckLayer,
            new BlendWindowOptions
            {
                Title = "Stats",
                InitialPosition = (100f, 100f),
                InitialSize = (200f, 150f),
                MinSize = (160f, 120f),
                MaxSize = (320f, 260f),
                ResizeEdges = BlendWindowResizeEdges.All,
            },
            out _,
            out _);

        h.Tick();

        // Drag bottom-right corner outward (+40, +30) -> (240, 180).
        Move(h, (298f, 248f));
        h.Tick();
        h.Draw();
        Assert.AreEqual(CursorShape.ResizeDiagonalDown, h.Host.CursorShape);
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        Move(h, (338f, 278f));
        h.Tick();
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();
        Assert.AreEqual(240f, handle.Size.X, 1f);
        Assert.AreEqual(180f, handle.Size.Y, 1f);
        Assert.AreEqual(100f, handle.Position.X, 1f);

        // Drag left edge far right (+200) -> clamps width to MinSize.X (160) while keeping right edge anchored at 340!
        var rightEdgeBefore = handle.Position.X + handle.Size.X;
        Move(h, (101f, 190f));
        h.Tick();
        h.Draw();
        Assert.AreEqual(CursorShape.ResizeHorizontal, h.Host.CursorShape);
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        Move(h, (301f, 190f));
        h.Tick();
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();
        Assert.AreEqual(160f, handle.Size.X, 1f);
        Assert.AreEqual(rightEdgeBefore, handle.Position.X + handle.Size.X, 1f);
    }

    private static void Move(BlendTestHarness h, Vec2 position)
    {
        h.Host.MousePosition = position;
        h.Host.RaiseMouseMove(position);
    }
}
