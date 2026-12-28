namespace AlvorKit;

/// <summary>Tests pre-baked <see cref="BitmapFontAtlas"/> fonts without FreeType across Measure, Write, Wrap, kerning, and scaling.</summary>
[TestClass]
public class BitmapFontTest
{
    /// <summary>Bitmap fonts render, measure, wrap, and kern through SpriteBatchWriter with zero FreeType usage.</summary>
    [TestMethod]
    public void BitmapFont_MeasureWriteWrapAndKerning_WorksWithoutFreeType()
    {
        var backend = new FontsTestGraphics();
        using var batch = new SpriteBatch(backend);
        var atlasTexture = new Texture(backend, (128u, 128u));
        BitmapFontGlyph[] glyphs =
        [
            new(new('A'), 0, (0f, 0f), (8f, 12f), (1f, 10f), 9f),
            new(new('V'), 0, (10f, 0f), (8f, 12f), (0f, 10f), 9f),
            new(new(' '), 0, (0f, 0f), (0f, 0f), (0f, 0f), 4f),
            new(new('?'), 0, (20f, 0f), (6f, 12f), (0f, 10f), 7f),
        ];
        BitmapFontKerning[] kernings = [new(new('A'), new('V'), -2f)];

        using var font = new Font(new BitmapFontAtlas(atlasTexture, 16, new(12f, -4f, 16f), glyphs, kernings, true));
        var native = font.Size(16);

        Assert.AreEqual(1, font.Textures.Length);
        Assert.AreSame(atlasTexture, font.Textures[0]);
        Assert.AreEqual(15f, batch.Writer.Measure(native, "AV"), 0.001f);
        Assert.AreEqual(16f, batch.Writer.MeasureAdvance(native, "AV"), 0.001f);
        Assert.AreEqual(13f, batch.Writer.MeasureAdvance(native, "A "), 0.001f);

        // Missing glyph falls back cleanly to '?'.
        var fallback = native.GlyphSlot(new Rune('Z'));
        Assert.AreEqual(new Vec2(20f, 0f), fallback.SourcePosition);
        Assert.AreEqual(new Vec2(6f, 12f), fallback.SourceSize);

        // Wrapped measurement splits words accurately.
        var wrapped = batch.Writer.MeasureWrapped(native, "AV AV", 20f);
        Assert.AreEqual(15f, wrapped.X, 0.001f);
        Assert.AreEqual(32f, wrapped.Y, 0.001f);

        // Write submits textured quads without FreeType.
        batch.Begin((200f, 200f));
        batch.Writer.Write(native, "AV", (10f, 20f), Vec4.One);
        batch.Writer.WriteWrapped(native, "AV AV", (10f, 40f), 20f, TextLineAlignment.Center, Vec4.One, 1f, 0f);
        batch.End();
        Assert.AreEqual(1, backend.FlushCalls);
        Assert.IsTrue(backend.LastVertices.Length >= 8);

        // Pack/ForcePack are safe no-ops on bitmap fonts.
        font.Pack();
        font.ForcePack();
        Assert.AreEqual(0, backend.CopyRegionCalls);
    }

    /// <summary>Requesting a non-native pixel size scales bitmap glyph metrics and display size while keeping exact texel coordinates.</summary>
    [TestMethod]
    public void BitmapFont_NonNativeSize_ScalesMetricsWhilePreservingAtlasTexels()
    {
        var backend = new FontsTestGraphics();
        using var batch = new SpriteBatch(backend);
        var atlasTexture = new Texture(backend, (64u, 64u));
        BitmapFontGlyph[] glyphs = [new(new('A'), 0, (4f, 8f), (8f, 12f), (1f, 10f), 10f)];
        BitmapFontKerning[] kernings = [new(new('A'), new('A'), -1f)];

        using var font = new Font(new BitmapFontAtlas(atlasTexture, 16, new(12f, -4f, 16f), glyphs, kernings, false));
        var doubled = font.Size(32);
        var slot = doubled.GlyphSlot(new Rune('A'));

        Assert.AreEqual(24f, doubled.Metrics.Ascender, 0.001f);
        Assert.AreEqual(-8f, doubled.Metrics.Descender, 0.001f);
        Assert.AreEqual(32f, doubled.Metrics.Height, 0.001f);
        Assert.AreEqual(new Vec2(4f, 8f), slot.SourcePosition);
        Assert.AreEqual(new Vec2(8f, 12f), slot.SourceSize);
        Assert.AreEqual(new Vec2(16f, 24f), slot.DisplaySize);
        Assert.AreEqual(new Vec2(2f, 20f), slot.Bearing);
        Assert.AreEqual(20f, slot.Glyph.Advance, 0.001f);
        Assert.AreEqual(-2f, doubled.Kerning(slot, slot), 0.001f);

        font.Dispose();
        Assert.IsFalse(((FontsTestTexture)atlasTexture.Backend).IsDisposed);
        atlasTexture.Dispose();
        Assert.IsTrue(((FontsTestTexture)atlasTexture.Backend).IsDisposed);
    }

    /// <summary>BitmapFontAtlas validates empty textures, non-positive native sizes, and out-of-range glyph texture indices.</summary>
    [TestMethod]
    public void BitmapFontAtlas_InvalidArguments_ThrowExpectedExceptions()
    {
        var backend = new FontsTestGraphics();
        using var texture = new Texture(backend, (32u, 32u));

        Assert.ThrowsException<ArgumentException>(() => new BitmapFontAtlas([], 16, new(12f, -4f, 16f), [], [], false));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new BitmapFontAtlas(texture, 0, new(12f, -4f, 16f), []));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            new BitmapFontAtlas(texture, 16, new(12f, -4f, 16f), [new(new('A'), 1, Vec2.Zero, Vec2.One, Vec2.Zero, 8f)]));
    }
}
