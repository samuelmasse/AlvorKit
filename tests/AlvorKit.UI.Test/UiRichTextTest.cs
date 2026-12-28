namespace AlvorKit;

/// <summary>Tests <see cref="UiRichText"/> wrapping, inline images, link hover/click, cursor shape, and steady-frame allocations.</summary>
[TestClass]
public class UiRichTextTest
{
    /// <summary>Rich text wraps mixed text/image/link segments, sets Hand cursor on link hover, invokes click, and allocates zero bytes on steady frames.</summary>
    [TestMethod]
    public void RichText_WrapsSegmentsHandlesLinkHoverClickAndZeroSteadyAllocations()
    {
        using var h = new UiTestHarness();
        using var font = CreateBitmapFont(h.Backend);
        using var icon = new Texture(h.Backend, (12u, 12u));
        string? clickedLink = null;

        Node(h.Ui, out var container)
            .SizeRelativeV((0, 0))
            .OffsetV((20, 20))
            .SizeV((120, 200))
            .InnerLayoutV(InnerLayout.VerticalList);

        var richText = new UiRichText(h.Runtime);
        var handle = richText.Create(
            container,
            font,
            16,
            Vec4.One,
            (1f, 0.8f, 0.2f, 1f),
            TextLineAlignment.Left,
            key => clickedLink = key);

        handle.SetSegments([
            UiRichTextSegment.Plain("Hi "),
            UiRichTextSegment.InlineImage(icon, (12f, 12f)),
            UiRichTextSegment.Break(),
            UiRichTextSegment.Link("Topic", "topic_key"),
            UiRichTextSegment.Plain(" end"),
        ]);

        // Initial layout computes two lines (16px each = 32px height).
        h.Frame();
        h.Draw();
        Assert.AreEqual(32f, handle.ContentHeight, 0.5f);
        Assert.AreEqual(32f, handle.Root.SizeR.Y, 0.5f);
        Assert.IsTrue(h.Backend.DrawCount > 0);

        // Hover over line 2 where "Topic" link starts (y = 20 + 24 = 44, x = 20 + 10 = 30).
        h.MoveMouse((30, 44));
        h.Frame();
        h.Draw();
        Assert.AreEqual("topic_key", handle.HoveredLink);
        Assert.AreEqual(CursorShape.Hand, h.Host.CursorShape);

        // Click fires link callback.
        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Frame();
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Frame();
        Assert.AreEqual("topic_key", clickedLink);

        // Move off link -> clears HoveredLink and restores default cursor.
        h.MoveMouse((30, 26));
        h.Frame();
        h.Draw();
        Assert.IsNull(handle.HoveredLink);
        Assert.AreEqual(CursorShape.Default, h.Host.CursorShape);

        // Warm steady frames and verify zero heap allocations during cached layout + draw.
        h.Frame();
        h.Draw();
        var before = GC.GetAllocatedBytesForCurrentThread();
        h.Frame();
        h.Draw();
        var after = GC.GetAllocatedBytesForCurrentThread();
        Assert.AreEqual(0L, after - before, $"Expected zero steady-frame allocations, observed {after - before} bytes.");
    }

    private static Font CreateBitmapFont(IGraphics2DBackend backend)
    {
        var tex = new Texture(backend, (128u, 32u));
        var chars = "HiTopicend ?".ToCharArray();
        var glyphs = new BitmapFontGlyph[chars.Length];

        for (var i = 0; i < chars.Length; i++)
        {
            var isSpace = chars[i] == ' ';
            glyphs[i] = new(
                new(chars[i]),
                0,
                (i * 10f, 0f),
                isSpace ? Vec2.Zero : (8f, 12f),
                (0f, 10f),
                isSpace ? 5f : 8f);
        }

        return new(new BitmapFontAtlas(tex, 16, new(12f, -4f, 16f), glyphs, [], true));
    }
}
