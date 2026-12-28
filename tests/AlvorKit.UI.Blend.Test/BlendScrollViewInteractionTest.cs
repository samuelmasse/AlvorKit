namespace AlvorKit;

/// <summary>Tests interactive scrollbar thumb dragging and track clicks on <see cref="BlendScrollView"/>.</summary>
[TestClass]
public class BlendScrollViewInteractionTest
{
    /// <summary>Dragging the scrollbar thumb smoothly updates handle.Offset and clamps to valid scroll bounds.</summary>
    [TestMethod]
    public void ScrollbarThumbDrag_AndTrackClick_UpdateHandleOffset()
    {
        using var h = new BlendTestHarness();
        UiSyntax.Node(h.Ui, out var container)
            .SizeRelativeV((0, 0))
            .OffsetV((20, 20))
            .SizeV((200, 100));

        var scroll = h.Blend.ScrollView.Create(container, out var viewport, out var content);
        viewport.Mutate().SizeRelativeV((1, 1));

        for (var i = 0; i < 20; i++)
        {
            UiSyntax.Node(content)
                .SizeRelativeV((1, 0))
                .SizeV((0, 20));
        }

        h.Tick();
        Assert.AreEqual(0f, scroll.Offset, 0.01f);

        // Scrollbar track sits on the right edge of viewport (x in [215, 220], y in [20, 120]).
        // Thumb starts at top (y in [20, 45]). Press thumb at (217, 30) and drag down 30px.
        Move(h, (217f, 30f));
        h.Tick();
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        Move(h, (217f, 60f));
        h.Tick();
        var afterDrag = scroll.Offset;
        Assert.IsTrue(afterDrag > 50f && afterDrag < 300f, $"Expected smooth thumb drag offset in (50, 300), got {afterDrag}");

        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();

        // Click near the bottom of the track (y = 115) -> jumps scroll offset to maximum (400 - 100 = 300).
        Move(h, (217f, 115f));
        h.Tick();
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        Assert.AreEqual(300f, scroll.Offset, 1f);
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();
    }

    private static void Move(BlendTestHarness h, Vec2 position)
    {
        h.Host.MousePosition = position;
        h.Host.RaiseMouseMove(position);
    }
}
