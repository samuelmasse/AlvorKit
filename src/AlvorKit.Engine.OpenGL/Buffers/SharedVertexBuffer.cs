namespace AlvorKit;

/// <summary>GPU array buffer backed by a <see cref="RangeAllocator"/> that can compact and resize itself.</summary>
[ExcludeFromCodeCoverage(Justification = "Moves bytes between live OpenGL buffers.")]
public class SharedVertexBuffer
{
    private readonly GlLayer gl;
    private readonly RangeAllocator allocator;
    private readonly GlBufferHandle vbo;
    private long size;

    /// <summary>Creates the shared vertex buffer in the supplied GL layer.</summary>
    public SharedVertexBuffer(GlLayer gl)
    {
        this.gl = gl;
        allocator = new(PackCallback, ResizeCallback);
        vbo = gl.GenBuffer();
        gl.BindBuffer(GlBufferTarget.ArrayBuffer, vbo);
        gl.BufferData(GlBufferTarget.ArrayBuffer, (nint)allocator.Size, 0, GlBufferUsage.DynamicDraw);
        gl.UnbindBuffer(GlBufferTarget.ArrayBuffer);
        size = allocator.Size;
    }

    /// <summary>Gets the backing allocator.</summary>
    public RangeAllocator Allocator => allocator;

    /// <summary>Gets the tracked vertex buffer object handle.</summary>
    public GlBufferHandle Vbo => vbo;

    /// <summary>Gets the backing buffer size in bytes.</summary>
    public long Size => size;

    /// <summary>Allocates or resizes a logical region in the backing buffer.</summary>
    public void Alloc(ref int allocation, int alignment, long allocSize) => allocator.Alloc(ref allocation, alignment, allocSize);

    /// <summary>Returns the aligned byte address for a logical allocation.</summary>
    public long Addr(int allocation) => allocator.Addr(allocation);

    /// <summary>Frees a logical allocation.</summary>
    public void Free(int allocation) => allocator.Free(allocation);

    /// <summary>Packs live allocations and shrinks the backing buffer when usage is far below capacity.</summary>
    public void TrimExcess() => allocator.TrimExcess();

    private unsafe void PackCallback()
    {
        var liveAllocations = allocator.Allocations;

        if (liveAllocations.IsEmpty)
            return;

        gl.BindBuffer(GlBufferTarget.CopyReadBuffer, vbo);
        var snapshot = NativeMemory.Alloc((nuint)size);
        var packedBytes = (nuint)allocator.Used;
        var packed = NativeMemory.Alloc(packedBytes);

        try
        {
            gl.GetBufferSubData(GlBufferTarget.CopyReadBuffer, 0, (nint)size, (nint)snapshot);
            var allocationSlots = allocator.AllocationSlots;
            var lastAllocationSlots = allocator.LastAllocationSlots;

            foreach (var allocation in liveAllocations)
            {
                var last = lastAllocationSlots[allocation];
                var current = allocationSlots[allocation];
                var source = (byte*)snapshot + allocator.AlignedAddr(last.Index, last.Alignment);
                var destination = (byte*)packed + allocator.AlignedAddr(current.Index, current.Alignment);
                Buffer.MemoryCopy(source, destination, current.Size, current.Size);
            }

            gl.BufferSubData(GlBufferTarget.CopyReadBuffer, 0, (nint)packedBytes, (nint)packed);
        }
        finally
        {
            NativeMemory.Free(packed);
            NativeMemory.Free(snapshot);
            gl.UnbindBuffer(GlBufferTarget.CopyReadBuffer);
        }
    }

    private unsafe void ResizeCallback(long newSize)
    {
        gl.BindBuffer(GlBufferTarget.CopyReadBuffer, vbo);

        if (allocator.Allocations.IsEmpty)
        {
            gl.BufferData(GlBufferTarget.CopyReadBuffer, (nint)newSize, 0, GlBufferUsage.DynamicDraw);
            gl.UnbindBuffer(GlBufferTarget.CopyReadBuffer);
            size = newSize;
            return;
        }

        var copyBytes = Math.Min(size, newSize);
        var snapshot = NativeMemory.Alloc((nuint)copyBytes);

        try
        {
            gl.GetBufferSubData(GlBufferTarget.CopyReadBuffer, 0, (nint)copyBytes, (nint)snapshot);
            gl.BufferData(GlBufferTarget.CopyReadBuffer, (nint)newSize, 0, GlBufferUsage.DynamicDraw);
            gl.BufferSubData(GlBufferTarget.CopyReadBuffer, 0, (nint)copyBytes, (nint)snapshot);
        }
        finally
        {
            NativeMemory.Free(snapshot);
            gl.UnbindBuffer(GlBufferTarget.CopyReadBuffer);
        }

        size = newSize;
    }
}
