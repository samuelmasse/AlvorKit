namespace AlvorKit;

/// <summary>Bridges managed <see cref="IPcmStream"/> factories into miniaudio's native virtual file system.</summary>
public unsafe class AudioVfs : IDisposable
{
    private readonly ConcurrentDictionary<string, PcmStreamOpener> openers = [];
    private Native* native;
    private long nextName;
    private string? failure;

    /// <summary>Gets the native VFS callback table address for miniaudio's resource manager.</summary>
    public nint Address => (nint)native;

    /// <summary>Gets the first worker-thread stream failure recorded, if any.</summary>
    public string? Failure => Volatile.Read(ref failure);

    /// <summary>Allocates the unmanaged callback table for miniaudio's VFS hooks.</summary>
    public AudioVfs()
    {
        native = (Native*)NativeMemory.AllocZeroed((nuint)sizeof(Native));
        native->Owner = GCHandle.ToIntPtr(GCHandle.Alloc(this));
        ref var table = ref native->Table;
        table.OnOpen = (nint)(delegate* unmanaged[Cdecl]<Native*, byte*, uint, nint*, MaResult>)&Open;
        table.OnClose = (nint)(delegate* unmanaged[Cdecl]<Native*, nint, MaResult>)&Close;
        table.OnRead = (nint)(delegate* unmanaged[Cdecl]<Native*, nint, byte*, nuint, nuint*, MaResult>)&Read;
        table.OnSeek = (nint)(delegate* unmanaged[Cdecl]<Native*, nint, long, MaSeekOrigin, MaResult>)&Seek;
        table.OnTell = (nint)(delegate* unmanaged[Cdecl]<Native*, nint, long*, MaResult>)&Tell;
        table.OnInfo = (nint)(delegate* unmanaged[Cdecl]<Native*, nint, MaFileInfo*, MaResult>)&Info;
    }

    /// <summary>Registers a stream opener under a unique virtual WAV path.</summary>
    public string Register(PcmStreamOpener opener) => Register(opener, ".wav");

    /// <summary>Registers a stream opener under a unique virtual path with <paramref name="extension"/> (for example <c>.wav</c> or <c>.mp3</c>).</summary>
    public string Register(PcmStreamOpener opener, string extension)
    {
        var normalized = NormalizeExtension(extension);
        var name = $"{Interlocked.Increment(ref nextName)}{normalized}";
        openers[name] = opener;
        return name;
    }

    /// <summary>Removes a previously registered virtual path.</summary>
    public void Remove(string name) => openers.TryRemove(name, out _);

    /// <summary>Records the first failure message observed on any thread.</summary>
    public void Record(string error) => Interlocked.CompareExchange(ref failure, error, null);

    /// <summary>Frees the native callback table and owner handle idempotently.</summary>
    public void Dispose()
    {
        if (native == null)
            return;

        GCHandle.FromIntPtr(native->Owner).Free();
        NativeMemory.Free(native);
        native = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult Open(Native* vfs, byte* path, uint mode, nint* handle)
    {
        var owner = (AudioVfs)GCHandle.FromIntPtr(vfs->Owner).Target!;
        *handle = 0;
        var key = Marshal.PtrToStringUTF8((nint)path);

        if (mode != 1 || key == null || !owner.openers.TryGetValue(key, out var opener))
            return MaResult.DoesNotExist;

        if (!opener(out var stream, out var error))
        {
            owner.Record(error);
            return MaResult.IoError;
        }

        *handle = GCHandle.ToIntPtr(GCHandle.Alloc(stream));
        return MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult Read(Native* vfs, nint handle, byte* output, nuint bytes, nuint* read)
    {
        *read = 0;
        var stream = Stream(handle);
        var target = new Span<byte>(output, (int)Math.Min(bytes, int.MaxValue));

        if (!stream.TryRead(target, out var count, out var error))
        {
            ((AudioVfs)GCHandle.FromIntPtr(vfs->Owner).Target!).Record(error);
            return MaResult.IoError;
        }

        *read = (nuint)count;
        return count == 0 && bytes != 0 ? MaResult.AtEnd : MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult Seek(Native* vfs, nint handle, long offset, MaSeekOrigin origin)
    {
        var stream = Stream(handle);
        var position = origin switch
        {
            MaSeekOrigin.SeekOriginStart => offset,
            MaSeekOrigin.SeekOriginCurrent => stream.Position + offset,
            MaSeekOrigin.SeekOriginEnd => stream.Length + offset,
            _ => -1,
        };

        if (position < 0 || position > stream.Length)
            return MaResult.BadSeek;

        stream.Position = position;
        return MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult Tell(Native* vfs, nint handle, long* position)
    {
        *position = Stream(handle).Position;
        return MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult Info(Native* vfs, nint handle, MaFileInfo* info)
    {
        info->SizeInBytes = (ulong)Stream(handle).Length;
        return MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult Close(Native* vfs, nint handle)
    {
        var reference = GCHandle.FromIntPtr(handle);
        ((IPcmStream)reference.Target!).Dispose();
        reference.Free();
        return MaResult.Success;
    }

    private static IPcmStream Stream(nint handle) => (IPcmStream)GCHandle.FromIntPtr(handle).Target!;

    private static string NormalizeExtension(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        return extension.StartsWith('.') ? extension : $".{extension}";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Native
    {
        public MaVfsCallbacks Table;
        public nint Owner;
    }
}
