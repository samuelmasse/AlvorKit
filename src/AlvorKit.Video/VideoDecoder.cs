namespace AlvorKit;

/// <summary>Demuxes and decodes video frames (top-down RGBA8) and audio chunks (interleaved float32 PCM).</summary>
public unsafe class VideoDecoder(Ffmpeg ffmpeg) : IDisposable
{
    private AvkVideoDecoder handle;
    private VideoInfo info;

    /// <summary>Gets whether a media file is currently open for decoding.</summary>
    public bool IsOpen => handle != default;

    /// <summary>Gets stream metadata for the currently opened media file.</summary>
    public VideoInfo Info => info;

    /// <summary>Opens a media file for decoding while keeping its native audio sample rate and channel count.</summary>
    public void Open(string path) => Open(path, 0, 0);

    /// <summary>Opens a media file for decoding with an optional target audio sample rate and channel count.</summary>
    public void Open(string path, int targetAudioSampleRate, int targetAudioChannels)
    {
        if (!TryOpen(path, targetAudioSampleRate, targetAudioChannels, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to open a media file for decoding while keeping its native audio format.</summary>
    public bool TryOpen(string path, out string error) => TryOpen(path, 0, 0, out error);

    /// <summary>Attempts to open a media file for decoding without throwing.</summary>
    public bool TryOpen(string path, int targetAudioSampleRate, int targetAudioChannels, out string error)
    {
        if (handle != default)
        {
            error = "Video decoder is already open.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Input media path must not be empty.";
            return false;
        }

        var opened = ffmpeg.VideoDecoderOpen(path, targetAudioSampleRate, targetAudioChannels);

        if (opened == default)
        {
            error = FormatNativeError($"open media '{path}'");
            return false;
        }

        if (ffmpeg.VideoDecoderGetInfo(opened, out var nativeInfo) != 0)
        {
            ffmpeg.VideoDecoderClose(opened);
            error = FormatNativeError($"read media info for '{path}'");
            return false;
        }

        handle = opened;
        info = VideoInfo.FromNative(in nativeInfo);
        error = "";
        return true;
    }

    /// <summary>Reads the next decoded video frame (tightly packed RGBA8) or audio chunk.</summary>
    public VideoReadResult ReadNext(Span<byte> rgbaOut, Span<float> audioOut) =>
        ReadNext(rgbaOut, info.RgbaStrideBytes, audioOut);

    /// <summary>Reads the next decoded video frame or audio chunk, throwing on error.</summary>
    public VideoReadResult ReadNext(Span<byte> rgbaOut, int rgbaStrideBytes, Span<float> audioOut)
    {
        if (!TryReadNext(rgbaOut, rgbaStrideBytes, audioOut, out var result, out var error))
            throw new InvalidDataException(error);

        return result;
    }

    /// <summary>Attempts to read the next decoded video frame (tightly packed RGBA8) or audio chunk.</summary>
    public bool TryReadNext(Span<byte> rgbaOut, Span<float> audioOut, out VideoReadResult result, out string error) =>
        TryReadNext(rgbaOut, info.RgbaStrideBytes, audioOut, out result, out error);

    /// <summary>Attempts to read the next decoded video frame or audio chunk without throwing.</summary>
    public bool TryReadNext(
        Span<byte> rgbaOut,
        int rgbaStrideBytes,
        Span<float> audioOut,
        out VideoReadResult result,
        out string error)
    {
        if (handle == default)
        {
            result = default;
            error = "Video decoder is not open.";
            return false;
        }

        if (!rgbaOut.IsEmpty && info.HasVideo)
        {
            var rowBytes = info.RgbaStrideBytes;

            if (rgbaStrideBytes < rowBytes)
            {
                result = default;
                error = $"RGBA output stride ({rgbaStrideBytes}) must be at least {rowBytes} bytes.";
                return false;
            }

            var requiredBytes = rgbaStrideBytes * (info.Size.Y - 1) + rowBytes;

            if (rgbaOut.Length < requiredBytes)
            {
                result = default;
                error = $"RGBA output buffer too small: need at least {requiredBytes} bytes, got {rgbaOut.Length}.";
                return false;
            }
        }

        var audioCapacity = info.HasAudio && info.AudioChannels > 0 ? audioOut.Length / info.AudioChannels : 0;
        FfmpegFrameKind kind;
        int audioFrames;
        long ptsUs;

        fixed (byte* rgbaPtr = rgbaOut)
        fixed (float* audioPtr = audioOut)
        {
            var rgbaAddr = rgbaOut.IsEmpty ? 0 : (nint)rgbaPtr;
            var audioAddr = audioCapacity == 0 ? 0 : (nint)audioPtr;
            kind = ffmpeg.VideoDecoderReadNext(
                handle, rgbaAddr, rgbaStrideBytes, audioAddr, audioCapacity, out audioFrames, out ptsUs);
        }

        if (kind == FfmpegFrameKind.FrameKindError)
        {
            result = default;
            error = FormatNativeError("decode media frame");
            return false;
        }

        var timestamp = ptsUs > 0 ? TimeSpan.FromTicks(ptsUs * TimeSpan.TicksPerMicrosecond) : TimeSpan.Zero;
        result = new(kind, audioFrames, timestamp);
        error = "";
        return true;
    }

    /// <summary>Seeks the decoder to <paramref name="timestamp"/> and flushes internal queues.</summary>
    public void Seek(TimeSpan timestamp)
    {
        if (!TrySeek(timestamp, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to seek the decoder to <paramref name="timestamp"/> without throwing.</summary>
    public bool TrySeek(TimeSpan timestamp, out string error)
    {
        if (handle == default)
        {
            error = "Video decoder is not open.";
            return false;
        }

        var timestampUs = Math.Max(0L, timestamp.Ticks / TimeSpan.TicksPerMicrosecond);

        if (ffmpeg.VideoDecoderSeek(handle, timestampUs) != 0)
        {
            error = FormatNativeError($"seek media to {timestamp}");
            return false;
        }

        error = "";
        return true;
    }

    /// <summary>Releases native decoder resources idempotently.</summary>
    public void Close()
    {
        if (handle == default)
            return;

        ffmpeg.VideoDecoderClose(handle);
        handle = default;
        info = default;
    }

    /// <summary>Releases native decoder resources idempotently.</summary>
    public void Dispose() => Close();

    private string FormatNativeError(string operation)
    {
        ffmpeg.LastError(out var native);
        return string.IsNullOrEmpty(native) ? $"Could not {operation}." : $"Could not {operation}: {native}";
    }
}
