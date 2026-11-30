namespace AlvorKit;

/// <summary>Owns the dynamic OpenGL vertex buffer used by the sprite batch.</summary>
internal class QuadVertexBuffer<T>(GlLayer gl, int vertexSize) : IDisposable where T : unmanaged
{
    private readonly GlBufferHandle id = gl.GenBuffer();
    private int capacity;

    /// <summary>Gets the tracked array-buffer handle.</summary>
    internal GlBufferHandle Id => id;

    /// <summary>Gets the number of vertices that fit in the current buffer allocation.</summary>
    internal int Capacity => capacity;

    /// <summary>Transfers a caller-owned vertex span into the buffer, growing storage only when needed.</summary>
    internal void Transfer(ReadOnlySpan<T> data)
    {
        gl.BindBuffer(GlBufferTarget.ArrayBuffer, id);

        if (capacity <= data.Length)
        {
            var newCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)data.Length + 1u);
            gl.BufferData(GlBufferTarget.ArrayBuffer, newCapacity * vertexSize, 0, GlBufferUsage.DynamicDraw);
            capacity = newCapacity;
        }

        gl.BufferSubData(GlBufferTarget.ArrayBuffer, 0, data);
        gl.UnbindBuffer(GlBufferTarget.ArrayBuffer);
    }

    /// <summary>Deletes the tracked array-buffer handle.</summary>
    public void Dispose() => gl.DeleteBuffer(id);
}
