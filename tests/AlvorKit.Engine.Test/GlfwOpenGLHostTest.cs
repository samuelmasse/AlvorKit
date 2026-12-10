namespace AlvorKit;

[TestClass]
public class GlfwOpenGLHostTest
{
    /// <summary>Default host requests a forward-compatible OpenGL 4.1 Core Profile context.</summary>
    [TestMethod]
    public void ConfigureWindow_Default_RequestsOpenGL41CoreForwardCompat()
    {
        var host = new GlfwOpenGLHost();
        var glfw = new RecordingGlfw();

        host.PrepareGlfw(glfw);
        host.ConfigureWindow(glfw);

        Assert.AreEqual(4, host.MajorVersion);
        Assert.AreEqual(1, host.MinorVersion);
        Assert.AreEqual(4, glfw.Hints[(int)GlfwWindowHint.ContextVersionMajor]);
        Assert.AreEqual(1, glfw.Hints[(int)GlfwWindowHint.ContextVersionMinor]);
        Assert.AreEqual((int)GlfwOpenGLProfile.CoreProfile, glfw.Hints[(int)GlfwWindowHint.OpenGLProfile]);
        Assert.AreEqual(1, glfw.Hints[(int)GlfwWindowHint.OpenGLForwardCompat]);
    }

    /// <summary>Explicit version constructor requests that OpenGL Core Profile version.</summary>
    [TestMethod]
    public void ConfigureWindow_Explicit46_RequestsOpenGL46CoreForwardCompat()
    {
        var host = new GlfwOpenGLHost(4, 6);
        var glfw = new RecordingGlfw();

        host.ConfigureWindow(glfw);

        Assert.AreEqual(4, host.MajorVersion);
        Assert.AreEqual(6, host.MinorVersion);
        Assert.AreEqual(4, glfw.Hints[(int)GlfwWindowHint.ContextVersionMajor]);
        Assert.AreEqual(6, glfw.Hints[(int)GlfwWindowHint.ContextVersionMinor]);
        Assert.AreEqual((int)GlfwOpenGLProfile.CoreProfile, glfw.Hints[(int)GlfwWindowHint.OpenGLProfile]);
        Assert.AreEqual(1, glfw.Hints[(int)GlfwWindowHint.OpenGLForwardCompat]);
    }

    /// <summary>Versions below AlvorKit's OpenGL 4.1 Core baseline or with negative minor versions are rejected.</summary>
    [TestMethod]
    public void Constructor_BelowOpenGL41OrNegativeMinor_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new GlfwOpenGLHost(3, 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new GlfwOpenGLHost(4, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new GlfwOpenGLHost(4, -1));
    }

    /// <summary>Async frame capture uses only OpenGL 4.1-compatible calls and preserves strict GlLayer bind state.</summary>
    [TestMethod]
    public void AsyncFrameCapture_UsesOpenGL41PathWithoutDsa()
    {
        var backend = new OpenGL41OnlyCaptureGl();
        using var gl = new RootGl(backend);
        using var capture = new OpenGLAsyncFrameCapture(gl);

        var firstReady = capture.TryCaptureBgr24((8u, 4u), 8, 4, out _, out _, out _);
        Assert.IsFalse(firstReady);
        Assert.AreEqual(1, backend.BlitCount);

        var secondReady = capture.TryCaptureBgr24((8u, 4u), 8, 4, out var width, out var height, out var buffer);
        Assert.IsTrue(secondReady);
        Assert.AreEqual(8, width);
        Assert.AreEqual(4, height);
        Assert.AreEqual(4 + 8 * 3 * 4, buffer.Length);
        Assert.AreEqual(0x5A, buffer[4]);
        Assert.AreEqual(0x5A, buffer[^1]);
        Assert.AreEqual(1, backend.ReadBackCount);

        var resizedReady = capture.TryCaptureBgr24((16u, 12u), 16, 0, out _, out _, out _);
        Assert.IsFalse(resizedReady);
        Assert.AreEqual(3, backend.BlitCount);
    }

    private class RecordingGlfw : GlfwNoop
    {
        private readonly Dictionary<int, int> hints = [];

        internal IReadOnlyDictionary<int, int> Hints => hints;

        public override void WindowHint(int hint, int value) => hints[hint] = value;
    }

    private unsafe class OpenGL41OnlyCaptureGl : GlNoop
    {
        private uint next = 1;
        private int blitCount;
        private int readBackCount;

        internal int BlitCount => blitCount;
        internal int ReadBackCount => readBackCount;

        public override void GenFramebuffers(int n, nint framebuffers)
        {
            var span = new Span<GlFramebufferHandle>((void*)framebuffers, n);

            for (var i = 0; i < span.Length; i++)
                span[i] = new(next++);
        }

        public override void GenRenderbuffers(int n, nint renderbuffers)
        {
            var span = new Span<GlRenderbufferHandle>((void*)renderbuffers, n);

            for (var i = 0; i < span.Length; i++)
                span[i] = new(next++);
        }

        public override void GenBuffers(int n, nint buffers)
        {
            var span = new Span<GlBufferHandle>((void*)buffers, n);

            for (var i = 0; i < span.Length; i++)
                span[i] = new(next++);
        }

        public override nint FenceSync(GlSyncCondition condition, GlSyncBehaviorFlags flags) => (nint)next++;

        public override GlSyncStatus ClientWaitSync(nint sync, GlSyncObjectMask flags, ulong timeout) =>
            GlSyncStatus.AlreadySignaled;

        public override void BlitFramebuffer(
            int srcX0,
            int srcY0,
            int srcX1,
            int srcY1,
            int dstX0,
            int dstY0,
            int dstX1,
            int dstY1,
            GlClearBufferMask mask,
            GlBlitFramebufferFilter filter) => blitCount++;

        public override void GetBufferSubData(GlBufferTarget target, nint offset, nint size, nint data)
        {
            readBackCount++;
            new Span<byte>((void*)data, (int)size).Fill(0x5A);
        }

        public override void CreateFramebuffers(int n, nint framebuffers) =>
            throw new EntryPointNotFoundException("glCreateFramebuffers");

        public override void CreateRenderbuffers(int n, nint renderbuffers) =>
            throw new EntryPointNotFoundException("glCreateRenderbuffers");

        public override void CreateBuffers(int n, nint buffers) =>
            throw new EntryPointNotFoundException("glCreateBuffers");

        public override void NamedRenderbufferStorage(
            GlRenderbufferHandle renderbuffer,
            GlInternalFormat internalformat,
            int width,
            int height) => throw new EntryPointNotFoundException("glNamedRenderbufferStorage");

        public override void NamedFramebufferRenderbuffer(
            GlFramebufferHandle framebuffer,
            GlFramebufferAttachment attachment,
            GlRenderbufferTarget renderbuffertarget,
            GlRenderbufferHandle renderbuffer) => throw new EntryPointNotFoundException("glNamedFramebufferRenderbuffer");

        public override void NamedBufferData(GlBufferHandle buffer, nint size, nint data, GlBufferUsage usage) =>
            throw new EntryPointNotFoundException("glNamedBufferData");

        public override void BlitNamedFramebuffer(
            GlFramebufferHandle readFramebuffer,
            GlFramebufferHandle drawFramebuffer,
            int srcX0,
            int srcY0,
            int srcX1,
            int srcY1,
            int dstX0,
            int dstY0,
            int dstX1,
            int dstY1,
            GlClearBufferMask mask,
            GlBlitFramebufferFilter filter) => throw new EntryPointNotFoundException("glBlitNamedFramebuffer");

        public override void GetNamedBufferSubData(GlBufferHandle buffer, nint offset, nint size, nint data) =>
            throw new EntryPointNotFoundException("glGetNamedBufferSubData");
    }
}
