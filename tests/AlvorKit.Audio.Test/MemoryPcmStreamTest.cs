namespace AlvorKit;

/// <summary>Tests in-memory PCM/encoded stream reading and extension-aware VFS registration.</summary>
[TestClass]
public class MemoryPcmStreamTest
{
    /// <summary>Reads and seeks cleanly across an in-memory byte buffer.</summary>
    [TestMethod]
    public void MemoryPcmStreamSupportsSequentialReadAndSeek()
    {
        byte[] payload = [1, 2, 3, 4, 5];
        using var stream = new MemoryPcmStream(payload);
        var buffer = new byte[3];

        Assert.IsTrue(stream.TryRead(buffer, out var firstRead, out var firstError));
        Assert.AreEqual(3, firstRead);
        Assert.AreEqual("", firstError);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, buffer);

        stream.Position = 4;
        Assert.IsTrue(stream.TryRead(buffer, out var secondRead, out _));
        Assert.AreEqual(1, secondRead);
        Assert.AreEqual((byte)5, buffer[0]);

        Assert.IsTrue(stream.TryRead(buffer, out var eofRead, out _));
        Assert.AreEqual(0, eofRead);
    }

    /// <summary>Registers virtual VFS entries using normalized caller extensions.</summary>
    [TestMethod]
    public void AudioVfsPreservesRequestedExtension()
    {
        using var vfs = new AudioVfs();

        byte[] zero = [0];
        var mp3 = vfs.Register(MemoryPcmStream.Opener(zero), "mp3");
        var wav = vfs.Register(MemoryPcmStream.Opener(zero));

        StringAssert.EndsWith(mp3, ".mp3");
        StringAssert.EndsWith(wav, ".wav");
        vfs.Remove(mp3);
        vfs.Remove(wav);
    }
}
