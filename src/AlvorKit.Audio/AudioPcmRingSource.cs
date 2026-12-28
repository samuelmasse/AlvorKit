namespace AlvorKit;

/// <summary>
/// Owns a native <see cref="MaDataSourceBase"/> backed by a lock-free float32 <see cref="MaPcmRb"/> ring buffer.
/// Pads transient underruns with silence until <see cref="Complete"/> is signaled, then drains to <see cref="MaResult.AtEnd"/>.
/// </summary>
internal unsafe class AudioPcmRingSource : IDisposable
{
    private readonly Ma ma;
    private NativeSource* native;

    internal nint DataSourceAddress => (nint)native;
    internal int SampleRate => native != null ? (int)native->SampleRate : 0;
    internal int Channels => native != null ? (int)native->Channels : 0;
    internal bool IsCompleted => native != null && Volatile.Read(ref native->Completed) != 0;
    internal int AvailableReadFrames => native != null ? (int)ma.PcmRbAvailableRead(&native->RingBuffer) : 0;
    internal int AvailableWriteFrames => native != null ? (int)ma.PcmRbAvailableWrite(&native->RingBuffer) : 0;

    private AudioPcmRingSource(Ma ma, NativeSource* native)
    {
        this.ma = ma;
        this.native = native;
    }

    internal static bool TryCreate(
        Ma ma,
        int sampleRate,
        int channels,
        int capacityFrames,
        [NotNullWhen(true)] out AudioPcmRingSource? ringSource,
        out string error)
    {
        ringSource = null;
        var source = (NativeSource*)NativeMemory.AllocZeroed((nuint)sizeof(NativeSource));
        source->Channels = (uint)channels;
        source->SampleRate = (uint)sampleRate;

        var rbResult = ma.PcmRbInit(MaFormat.FormatF32, (uint)channels, (uint)capacityFrames, 0, null, &source->RingBuffer);

        if (rbResult != MaResult.Success)
        {
            NativeMemory.Free(source);
            error = AudioMixer.FormatError(rbResult, "initialize PCM ring buffer");
            return false;
        }

        ma.PcmRbSetSampleRate(&source->RingBuffer, (uint)sampleRate);

        source->Vtable.OnRead = (nint)(delegate* unmanaged[Cdecl]<NativeSource*, float*, ulong, ulong*, MaResult>)&OnRead;
        source->Vtable.OnSeek = (nint)(delegate* unmanaged[Cdecl]<NativeSource*, ulong, MaResult>)&OnSeek;
        source->Vtable.OnGetDataFormat =
            (nint)(delegate* unmanaged[Cdecl]<NativeSource*, MaFormat*, uint*, uint*, byte*, nuint, MaResult>)&OnGetDataFormat;
        source->Vtable.OnGetCursor = (nint)(delegate* unmanaged[Cdecl]<NativeSource*, ulong*, MaResult>)&OnGetCursor;
        source->Vtable.OnGetLength = (nint)(delegate* unmanaged[Cdecl]<NativeSource*, ulong*, MaResult>)&OnGetLength;

        var dsConfig = ma.DataSourceConfigInit();
        dsConfig.Vtable = &source->Vtable;
        var dsResult = ma.DataSourceInit(&dsConfig, (nint)source);

        if (dsResult != MaResult.Success)
        {
            ma.PcmRbUninit(&source->RingBuffer);
            NativeMemory.Free(source);
            error = AudioMixer.FormatError(dsResult, "initialize PCM data source");
            return false;
        }

        var created = new AudioPcmRingSource(ma, source);
        source->Owner = GCHandle.ToIntPtr(GCHandle.Alloc(created));
        ringSource = created;
        error = "";
        return true;
    }

    internal int Write(ReadOnlySpan<float> interleavedSamples)
    {
        if (native == null || interleavedSamples.IsEmpty)
            return 0;

        var ch = (int)native->Channels;

        if (interleavedSamples.Length % ch != 0)
            throw new ArgumentException("Sample count must be a whole multiple of the voice channel count.", nameof(interleavedSamples));

        var framesRemaining = interleavedSamples.Length / ch;
        var framesWritten = 0;

        while (framesRemaining > 0)
        {
            var chunkFrames = (uint)framesRemaining;
            float* writePtr = null;
            var result = ma.PcmRbAcquireWrite(&native->RingBuffer, (nint)(&chunkFrames), (nint)(&writePtr));

            if (result != MaResult.Success || chunkFrames == 0 || writePtr == null)
                break;

            var sampleCount = (int)chunkFrames * ch;
            interleavedSamples.Slice(framesWritten * ch, sampleCount).CopyTo(new Span<float>(writePtr, sampleCount));
            ma.PcmRbCommitWrite(&native->RingBuffer, chunkFrames);
            framesWritten += (int)chunkFrames;
            framesRemaining -= (int)chunkFrames;
        }

        return framesWritten;
    }

    internal void Complete()
    {
        if (native != null)
            Volatile.Write(ref native->Completed, 1);
    }

    internal void Clear()
    {
        if (native == null)
            return;

        Volatile.Write(ref native->Completed, 0);
        ma.PcmRbReset(&native->RingBuffer);
    }

    public void Dispose()
    {
        if (native == null)
            return;

        var ownerHandle = native->Owner;
        ma.DataSourceUninit((nint)native);
        ma.PcmRbUninit(&native->RingBuffer);
        NativeMemory.Free(native);
        native = null;

        if (ownerHandle != 0)
            GCHandle.FromIntPtr(ownerHandle).Free();
    }

    private MaResult ReadSamples(NativeSource* source, float* output, ulong frameCount, ulong* framesRead)
    {
        var ch = source->Channels;
        ulong total = 0;

        while (total < frameCount)
        {
            var chunk = (uint)Math.Min(frameCount - total, uint.MaxValue);
            float* readPtr = null;
            var result = ma.PcmRbAcquireRead(&source->RingBuffer, (nint)(&chunk), (nint)(&readPtr));

            if (result != MaResult.Success || chunk == 0 || readPtr == null)
                break;

            var count = (int)(chunk * ch);
            new ReadOnlySpan<float>(readPtr, count).CopyTo(new Span<float>(output + (total * ch), count));
            ma.PcmRbCommitRead(&source->RingBuffer, chunk);
            total += chunk;
        }

        Interlocked.Add(ref source->FramesRead, (long)total);

        if (total < frameCount && Volatile.Read(ref source->Completed) == 0)
        {
            new Span<float>(output + (total * ch), (int)((frameCount - total) * ch)).Clear();
            *framesRead = frameCount;
            return MaResult.Success;
        }

        *framesRead = total;
        return total > 0 ? MaResult.Success : MaResult.AtEnd;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult OnRead(NativeSource* source, float* output, ulong frameCount, ulong* framesRead) =>
        ((AudioPcmRingSource)GCHandle.FromIntPtr(source->Owner).Target!).ReadSamples(source, output, frameCount, framesRead);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult OnSeek(NativeSource* source, ulong frameIndex) => MaResult.NotImplemented;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult OnGetDataFormat(
        NativeSource* source,
        MaFormat* format,
        uint* channels,
        uint* sampleRate,
        byte* channelMap,
        nuint channelMapCap)
    {
        if (format != null)
            *format = MaFormat.FormatF32;

        if (channels != null)
            *channels = source->Channels;

        if (sampleRate != null)
            *sampleRate = source->SampleRate;

        return MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult OnGetCursor(NativeSource* source, ulong* cursor)
    {
        *cursor = (ulong)Volatile.Read(ref source->FramesRead);
        return MaResult.Success;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static MaResult OnGetLength(NativeSource* source, ulong* length)
    {
        *length = 0;
        return MaResult.NotImplemented;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSource
    {
        public MaDataSourceBase Base;
        public MaPcmRb RingBuffer;
        public MaDataSourceVtable Vtable;
        public nint Owner;
        public uint Channels;
        public uint SampleRate;
        public int Completed;
        public long FramesRead;
    }
}
