namespace AlvorKit;

/// <summary>Verifies <see cref="AppTitle"/> resolves assembly title metadata deterministically.</summary>
[TestClass]
public class AppTitleTest
{
    /// <summary>Resolving an SDK-built assembly returns its generated AssemblyTitleAttribute value.</summary>
    [TestMethod]
    public void Resolve_ReturnsDeclaredAssemblyTitle()
    {
        var title = AppTitle.Resolve(typeof(AppTitleTest).Assembly);

        Assert.AreEqual("AlvorKit.Engine.Test", title);
    }

    /// <summary>Resolving a missing assembly rejects clearly rather than inventing a fallback title.</summary>
    [TestMethod]
    public void Resolve_ThrowsWhenAssemblyIsMissing()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => AppTitle.Resolve(null));
    }
}
