namespace AlvorKit;

/// <summary>Non-stalling GPU bilinear downscaler and double-buffered PBO readback for live AlvorBridge frame capture.</summary>
/// <param name="gl">Root OpenGL layer owning the temporary capture FBO, renderbuffer, PBOs, and fences.</param>
[ExcludeFromCodeCoverage]
internal class OpenGLAsyncFrameCapture(RootGl gl) : IDisposable
{
    private const int SlotCount = 2;

    private readonly GlBufferHandle[] pbos = new GlBufferHandle[SlotCount];
    private readonly nint[] fences = new nint[SlotCount];
    private CaptureState state;

    /// <summary>
    /// Harvests the previously completed async PBO readback (if signaled) and kicks off the next GPU bilinear
    /// downscale + async PBO readback without stalling the render pipeline.
    /// </summary>
    internal bool TryCaptureBgr24(
        Vec2u sourceSize,
        int maxWidth,
        int leadingOffset,
        out int width,
        out int height,
        out byte[] buffer)
    {
        width = 0;
        height = 0;
        buffer = [];

        if (state.Disposed || sourceSize.X == 0 || sourceSize.Y == 0)
            return false;

        var srcWidth = (int)sourceSize.X;
        var srcHeight = (int)sourceSize.Y;
        var dstWidth = maxWidth > 0 && srcWidth > maxWidth ? maxWidth : srcWidth;
        var dstHeight = dstWidth == srcWidth
            ? srcHeight
            : Math.Max(1, (int)Math.Round(srcHeight * (dstWidth / (double)srcWidth)));

        EnsureTargets(dstWidth, dstHeight);

        var stride = (dstWidth * 3 + 3) & ~3;
        var pixelBytes = stride * dstHeight;
        var captured = TryHarvestCompleted(leadingOffset, pixelBytes, out buffer);

        if (captured)
        {
            width = dstWidth;
            height = dstHeight;
        }

        ScheduleCapture(srcWidth, srcHeight, dstWidth, dstHeight);
        return captured;
    }

    /// <summary>Releases any lazily created FBO, renderbuffer, PBOs, and pending sync fences.</summary>
    public void Dispose()
    {
        if (state.Disposed)
            return;

        state.Disposed = true;
        DeleteFences();

        if (!state.Allocated)
            return;

        gl.DeleteBuffers(pbos);
        gl.DeleteRenderbuffer(state.Rbo);
        gl.DeleteFramebuffer(state.Fbo);
        state.Allocated = false;
    }

    private bool TryHarvestCompleted(int leadingOffset, int pixelBytes, out byte[] buffer)
    {
        for (var attempt = 0; attempt < SlotCount; attempt++)
        {
            var slot = (state.WriteSlot + attempt) % SlotCount;
            var fence = fences[slot];

            if (fence == 0)
                continue;

            var status = gl.ClientWaitSync(fence, 0, 0);

            if (status is not (GlSyncStatus.AlreadySignaled or GlSyncStatus.ConditionSatisfied))
                continue;

            gl.DeleteSync(fence);
            fences[slot] = 0;

            buffer = new byte[leadingOffset + pixelBytes];
            gl.BindBuffer(GlBufferTarget.PixelPackBuffer, pbos[slot]);

            unsafe
            {
                fixed (byte* ptr = &buffer[leadingOffset])
                    gl.GetBufferSubData(GlBufferTarget.PixelPackBuffer, 0, pixelBytes, (nint)ptr);
            }

            gl.UnbindBuffer(GlBufferTarget.PixelPackBuffer);
            return true;
        }

        buffer = [];
        return false;
    }

    private void ScheduleCapture(int srcWidth, int srcHeight, int dstWidth, int dstHeight)
    {
        if (fences[state.WriteSlot] != 0)
            return;

        gl.BindFramebuffer(GlFramebufferTarget.DrawFramebuffer, state.Fbo);
        gl.DrawBuffer(GlDrawBufferMode.ColorAttachment0);
        gl.BlitFramebuffer(
            0,
            0,
            srcWidth,
            srcHeight,
            0,
            0,
            dstWidth,
            dstHeight,
            GlClearBufferMask.ColorBufferBit,
            GlBlitFramebufferFilter.Linear);
        gl.ResetDrawBuffers();
        gl.UnbindFramebuffer(GlFramebufferTarget.DrawFramebuffer);

        gl.BindFramebuffer(GlFramebufferTarget.ReadFramebuffer, state.Fbo);
        gl.ReadBuffer(GlReadBufferMode.ColorAttachment0);
        gl.BindBuffer(GlBufferTarget.PixelPackBuffer, pbos[state.WriteSlot]);
        gl.ReadPixels(0, 0, dstWidth, dstHeight, GlPixelFormat.Bgr, GlPixelType.UnsignedByte, 0);
        gl.UnbindBuffer(GlBufferTarget.PixelPackBuffer);
        gl.ResetReadBuffer();
        gl.UnbindFramebuffer(GlFramebufferTarget.ReadFramebuffer);

        fences[state.WriteSlot] = gl.FenceSync(GlSyncCondition.SyncGpuCommandsComplete, 0);
        state.WriteSlot = (state.WriteSlot + 1) % SlotCount;
    }

    private void EnsureTargets(int dstWidth, int dstHeight)
    {
        if (state.Allocated && state.Width == dstWidth && state.Height == dstHeight)
            return;

        DeleteFences();

        if (!state.Allocated)
        {
            state.Fbo = gl.GenFramebuffer();
            state.Rbo = gl.GenRenderbuffer();
            gl.GenBuffers(pbos);
            state.Allocated = true;
        }

        var stride = (dstWidth * 3 + 3) & ~3;
        var pixelBytes = stride * dstHeight;

        gl.BindRenderbuffer(GlRenderbufferTarget.Renderbuffer, state.Rbo);
        gl.RenderbufferStorage(GlRenderbufferTarget.Renderbuffer, GlInternalFormat.Rgb8, dstWidth, dstHeight);
        gl.UnbindRenderbuffer(GlRenderbufferTarget.Renderbuffer);

        gl.BindFramebuffer(GlFramebufferTarget.DrawFramebuffer, state.Fbo);
        gl.FramebufferRenderbuffer(
            GlFramebufferTarget.DrawFramebuffer,
            GlFramebufferAttachment.ColorAttachment0,
            GlRenderbufferTarget.Renderbuffer,
            state.Rbo);
        gl.UnbindFramebuffer(GlFramebufferTarget.DrawFramebuffer);

        for (var i = 0; i < SlotCount; i++)
        {
            gl.BindBuffer(GlBufferTarget.PixelPackBuffer, pbos[i]);
            gl.BufferData(GlBufferTarget.PixelPackBuffer, pixelBytes, 0, GlBufferUsage.StreamRead);
            gl.UnbindBuffer(GlBufferTarget.PixelPackBuffer);
        }

        state.Width = dstWidth;
        state.Height = dstHeight;
        state.WriteSlot = 0;
    }

    private void DeleteFences()
    {
        for (var i = 0; i < SlotCount; i++)
        {
            if (fences[i] != 0)
            {
                gl.DeleteSync(fences[i]);
                fences[i] = 0;
            }
        }
    }

    private struct CaptureState
    {
        public GlFramebufferHandle Fbo;
        public GlRenderbufferHandle Rbo;
        public int Width;
        public int Height;
        public int WriteSlot;
        public bool Allocated;
        public bool Disposed;
    }
}
