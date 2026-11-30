namespace AlvorKit;

/// <summary>Tests the top-level sprite batch lifecycle.</summary>
[TestClass]
public class SpriteBatchTest
{
    /// <summary>Beginning a batch twice surfaces the lifecycle guard.</summary>
    [TestMethod]
    public void Begin_Twice_Throws()
    {
        var (_, graphics, spriteBatch) = CreateSpriteBatch();
        using (graphics)
        using (spriteBatch)
        {
            spriteBatch.Begin(Vec2.One);

            Assert.Throws<InvalidOperationException>(() => spriteBatch.Begin(Vec2.One));
        }
    }

    /// <summary>Ending without a matching begin surfaces the lifecycle guard.</summary>
    [TestMethod]
    public void End_WithNoBegin_Throws()
    {
        var (_, graphics, spriteBatch) = CreateSpriteBatch();
        using (graphics)
        using (spriteBatch)
            Assert.Throws<InvalidOperationException>(spriteBatch.End);
    }

    /// <summary>An empty begin/end pair succeeds and leaves the batch reusable.</summary>
    [TestMethod]
    public void BeginAndEnd_EmptyBatch_Succeeds()
    {
        var (_, graphics, spriteBatch) = CreateSpriteBatch();
        using (graphics)
        using (spriteBatch)
        {
            spriteBatch.Begin((100f, 100f));
            spriteBatch.End();
            spriteBatch.Begin((100f, 100f));
            spriteBatch.End();
        }
    }

    /// <summary>The default OpenGL backend builds its built-in shaders from the reported texture-slot count.</summary>
    [TestMethod]
    public void Constructor_WithDefaultShaders_Succeeds()
    {
        var (_, gl) = Graphics2DTestHarness.CreateLayer();
        using var graphics = new OpenGLGraphics2DBackend(gl);
        using var spriteBatch = new SpriteBatch(graphics);

        Assert.IsNotNull(spriteBatch.Writer);
    }

    /// <summary>Disposing the sprite batch and backend deletes all owned OpenGL resources.</summary>
    [TestMethod]
    public void Dispose_DeletesOwnedResources()
    {
        var (backend, graphics, spriteBatch) = CreateSpriteBatch();

        spriteBatch.Dispose();
        graphics.Dispose();

        Assert.IsTrue(backend.Deleted.Count >= 5);
    }

    /// <summary>A drawn batch flushes one draw call through the backend.</summary>
    [TestMethod]
    public void Draw_Basic_EndFlushesDrawCall()
    {
        var (backend, graphics, spriteBatch) = CreateSpriteBatch();
        using (graphics)
        using (spriteBatch)
        {
            spriteBatch.Begin((100f, 100f));
            spriteBatch.Writer.Draw(Vec2.Zero, (10f, 10f));
            spriteBatch.End();
        }

        Assert.AreEqual(1, backend.DrawElementsCalls);
    }

    /// <summary>Many draws can be flushed repeatedly after buffers have grown.</summary>
    [TestMethod]
    public void Draw_Many_EndSucceedsTwice()
    {
        var (_, graphics, spriteBatch) = CreateSpriteBatch();
        using (graphics)
        using (spriteBatch)
        {
            for (var pass = 0; pass < 2; pass++)
            {
                spriteBatch.Begin((100f, 100f));

                for (var i = 0; i < 128; i++)
                    spriteBatch.Writer.Draw(Vec2.Zero, Vec2.One);

                spriteBatch.End();
            }
        }
    }

    /// <summary>Draw overload combinations accept every rotation and flip combination.</summary>
    [TestMethod]
    public void Draw_VariousOptions_Succeeds()
    {
        var (_, graphics, spriteBatch) = CreateSpriteBatch();
        using (graphics)
        using (spriteBatch)
        using (var texture = new Texture(graphics, Vec2u.One))
        {
            foreach (var rotation in Enum.GetValues<SpriteBatchRotation>())
            {
                spriteBatch.Writer.Draw(texture, Vec2.Zero, Vec2.One, Vec2.Zero, Vec2.One, Vec4.One, rotation, SpriteBatchFlip.None);
                spriteBatch.Writer.Draw(texture, Vec2.Zero, Vec2.One, Vec2.Zero, Vec2.One, Vec4.One, rotation, SpriteBatchFlip.Horizontal);
                spriteBatch.Writer.Draw(texture, Vec2.Zero, Vec2.One, Vec2.Zero, Vec2.One, Vec4.One, rotation, SpriteBatchFlip.Vertical);
                spriteBatch.Writer.Draw(
                    texture,
                    Vec2.Zero,
                    Vec2.One,
                    Vec2.Zero,
                    Vec2.One,
                    Vec4.One,
                    rotation,
                    SpriteBatchFlip.Horizontal | SpriteBatchFlip.Vertical);
            }
        }
    }

    private static (Graphics2DTestGl GlBackend, OpenGLGraphics2DBackend Graphics, SpriteBatch SpriteBatch) CreateSpriteBatch()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        return (backend, graphics, new SpriteBatch(graphics));
    }
}
