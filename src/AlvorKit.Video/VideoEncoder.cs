namespace AlvorKit;

/// <summary>Encodes RGBA8 video frames and optional interleaved float32 PCM audio into a media container.</summary>
public unsafe class VideoEncoder(Ffmpeg ffmpeg) : IPcmAudioSink, IDisposable
{
    private AvkVideoEncoder handle;
    private Vec2i size;
    private int audioSampleRate;
    private int audioChannels;
    private long framesWritten;
    private string? outputPath;
    private string? failure;

    /// <summary>Gets whether an output media file is currently open for encoding.</summary>
    public bool IsOpen => handle != default;

    /// <summary>Gets the configured frame dimensions in pixels.</summary>
    public Vec2i Size => size;

    /// <summary>Gets the number of video frames encoded into the current output.</summary>
    public long FramesWritten => framesWritten;

    /// <summary>Gets the path of the most recently opened output file, if any.</summary>
    public string? OutputPath => outputPath;

    /// <summary>Gets the first asynchronous audio sink failure recorded, if any.</summary>
    public string? Failure => failure;

    /// <summary>Opens an output media file for encoding, throwing on failure.</summary>
    public void Open(string path, VideoEncodeOptions options)
    {
        if (!TryOpen(path, options, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to open an output media file for encoding without throwing.</summary>
    public bool TryOpen(string path, VideoEncodeOptions options, out string error)
    {
        if (handle != default)
        {
            error = "Video encoder is already open.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Output video path must not be empty.";
            return false;
        }

        if (options.Size.X <= 0 || options.Size.Y <= 0)
        {
            error = $"Video dimensions must be positive (got {options.Size.X}x{options.Size.Y}).";
            return false;
        }

        if (options.FpsNum <= 0 || options.FpsDen <= 0)
        {
            error = $"Video frame rate must be positive (got {options.FpsNum}/{options.FpsDen}).";
            return false;
        }

        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var native = options.ToNative();
        var opened = ffmpeg.VideoEncoderOpen(path, in native);

        if (opened == default)
        {
            error = FormatNativeError($"open video encoder for '{path}'");
            return false;
        }

        handle = opened;
        size = options.Size;
        audioSampleRate = options.Audio.Enabled ? options.Audio.SampleRate : 0;
        audioChannels = options.Audio.Enabled ? options.Audio.Channels : 0;
        framesWritten = 0;
        outputPath = path;
        failure = null;
        error = "";
        return true;
    }

    /// <summary>Encodes one tightly packed RGBA8 video frame at the next sequential frame index.</summary>
    public void WriteVideoFrame(ReadOnlySpan<byte> rgba) => WriteVideoFrame(rgba, size.X * 4, framesWritten);

    /// <summary>Encodes one RGBA8 video frame with an explicit row stride and presentation frame index.</summary>
    public void WriteVideoFrame(ReadOnlySpan<byte> rgba, int strideBytes, long frameIndex)
    {
        if (!TryWriteVideoFrame(rgba, strideBytes, frameIndex, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to encode one tightly packed RGBA8 video frame at the next sequential frame index.</summary>
    public bool TryWriteVideoFrame(ReadOnlySpan<byte> rgba, out string error) =>
        TryWriteVideoFrame(rgba, size.X * 4, framesWritten, out error);

    /// <summary>Attempts to encode one RGBA8 video frame with an explicit row stride and frame index.</summary>
    public bool TryWriteVideoFrame(ReadOnlySpan<byte> rgba, int strideBytes, long frameIndex, out string error)
    {
        if (handle == default)
        {
            error = "Video encoder is not open.";
            return false;
        }

        var rowBytes = size.X * 4;

        if (strideBytes < rowBytes)
        {
            error = $"Row stride ({strideBytes}) must be at least {rowBytes} bytes.";
            return false;
        }

        var requiredBytes = strideBytes * (size.Y - 1) + rowBytes;

        if (rgba.Length < requiredBytes)
        {
            error = $"RGBA buffer too small: need at least {requiredBytes} bytes, got {rgba.Length}.";
            return false;
        }

        int result;

        fixed (byte* ptr = rgba)
            result = ffmpeg.VideoEncoderWriteVideoRgba(handle, (nint)ptr, strideBytes, frameIndex);

        if (result != 0)
        {
            error = FormatNativeError("encode video frame");
            return false;
        }

        framesWritten++;
        error = "";
        return true;
    }

    /// <summary>Encodes interleaved float32 PCM audio frames, throwing on failure.</summary>
    public void WriteAudioSamples(ReadOnlySpan<float> samples, int frameCount)
    {
        if (!TryWriteAudioSamples(samples, frameCount, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to encode interleaved float32 PCM audio frames without throwing.</summary>
    public bool TryWriteAudioSamples(ReadOnlySpan<float> samples, int frameCount, out string error)
    {
        if (handle == default)
        {
            error = "Video encoder is not open.";
            return false;
        }

        if (audioChannels <= 0)
        {
            error = "Video encoder was opened without an audio stream.";
            return false;
        }

        if (frameCount < 0)
        {
            error = "Audio frame count must not be negative.";
            return false;
        }

        if (frameCount == 0)
        {
            error = "";
            return true;
        }

        var requiredSamples = frameCount * audioChannels;

        if (samples.Length < requiredSamples)
        {
            error = $"Audio buffer too small: need {requiredSamples} samples, got {samples.Length}.";
            return false;
        }

        int result;

        fixed (float* ptr = samples)
            result = ffmpeg.VideoEncoderWriteAudioF32(handle, (nint)ptr, frameCount);

        if (result != 0)
        {
            error = FormatNativeError("encode audio samples");
            return false;
        }

        error = "";
        return true;
    }

    /// <inheritdoc />
    void IPcmAudioSink.WriteSamples(ReadOnlySpan<float> samples, int frames, int sampleRate, int channels)
    {
        if (handle == default || audioChannels <= 0 || frames <= 0)
            return;

        if (sampleRate != audioSampleRate || channels != audioChannels)
        {
            failure ??= $"Audio sink mismatch: expected {audioSampleRate} Hz/{audioChannels} ch, got {sampleRate} Hz/{channels} ch.";
            return;
        }

        if (!TryWriteAudioSamples(samples, frames, out var error))
            failure ??= error;
    }

    /// <summary>Flushes buffered packets, writes the container trailer, and closes the output file.</summary>
    public void Finish()
    {
        if (!TryFinish(out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to flush packets, write the container trailer, and close the output file.</summary>
    public bool TryFinish(out string error)
    {
        if (handle == default)
        {
            error = "Video encoder is not open.";
            return false;
        }

        var result = ffmpeg.VideoEncoderFinish(handle);
        Close();

        if (result != 0)
        {
            error = FormatNativeError("finish video encoding");
            return false;
        }

        if (failure != null)
        {
            error = failure;
            return false;
        }

        error = "";
        return true;
    }

    /// <summary>Releases native encoder resources idempotently without writing a trailer.</summary>
    public void Close()
    {
        if (handle == default)
            return;

        ffmpeg.VideoEncoderClose(handle);
        handle = default;
    }

    /// <summary>Releases native encoder resources idempotently.</summary>
    public void Dispose() => Close();

    private string FormatNativeError(string operation)
    {
        ffmpeg.LastError(out var native);
        return string.IsNullOrEmpty(native) ? $"Could not {operation}." : $"Could not {operation}: {native}";
    }
}
