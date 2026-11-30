namespace AlvorKit;

/// <summary>Tests shared font context resource ownership.</summary>
[TestClass]
public class FontContextTest
{
    /// <summary>Context disposal releases the scratch atlas tablet and FreeType library.</summary>
    [TestMethod]
    public void ConstructorAndDispose_InitializesAndReleasesResources()
    {
        var (backend, driver, batch, context) = FontsTestHarness.CreateContext();

        Assert.AreEqual(1, driver.InitFreeTypeCount);
        Assert.AreEqual(0, driver.DoneFreeTypeCount);
        var disposedBefore = backend.Disposed.Count;

        context.Dispose();

        Assert.AreEqual(1, driver.DoneFreeTypeCount);
        Assert.AreEqual(disposedBefore + 1, backend.Disposed.Count);

        batch.Dispose();
        driver.Dispose();
    }
}
