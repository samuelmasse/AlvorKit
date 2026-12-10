namespace AlvorKit;

/// <summary>Tests built-in default window icon decoding and application.</summary>
[TestClass]
public class RootWindowIconTest
{
    /// <summary>Applies all seven canonical resolutions from the embedded default AlvorKit icon.</summary>
    [TestMethod]
    public void ApplyUsesEmbeddedDefaultAlvorKitIconWhenEntryAssemblyHasNone()
    {
        var host = new FakeWindowHost();

        RootWindowIcon.Apply(host, typeof(RootWindowIconTest).Assembly);

        uint[] expectedSizes = [16, 24, 32, 48, 64, 128, 256];
        Assert.HasCount(expectedSizes.Length, host.LastIcons);

        for (var i = 0; i < expectedSizes.Length; i++)
        {
            var expected = expectedSizes[i];
            Assert.AreEqual(new Vec2u(expected, expected), host.LastIcons[i].Size);
            Assert.AreEqual((int)(expected * expected), host.LastIcons[i].Pixels.Length);
        }
    }

    /// <summary>Rejects truncated or malformed ICO headers.</summary>
    [TestMethod]
    public void DecodeRejectsMalformedIcoData()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => IconIcoDecoder.Decode([1, 2, 3]));
        Assert.ThrowsExactly<InvalidDataException>(() => IconIcoDecoder.Decode([0, 0, 2, 0, 1, 0]));
    }
}
