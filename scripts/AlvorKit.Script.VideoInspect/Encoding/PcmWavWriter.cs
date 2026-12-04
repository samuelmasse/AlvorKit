namespace AlvorKit;

/// <summary>Writes interleaved floating-point PCM audio as a standard 16-bit little-endian WAV file.</summary>
internal static class PcmWavWriter
{
    /// <summary>Creates a 16-bit PCM WAV file from interleaved float32 samples in [-1, 1].</summary>
    internal static void WriteFile(string path, int sampleRate, int channels, ReadOnlySpan<float> samples)
    {
        if (sampleRate <= 0 || channels <= 0)
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "Audio sample rate and channels must be positive.");

        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var dataBytes = samples.Length * sizeof(short);
        var header = new byte[44];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4, 4), (uint)(36 + dataBytes));
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(header, 8);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16, 4), 16u);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(20, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(22, 2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(24, 4), (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(28, 4), (uint)(sampleRate * channels * sizeof(short)));
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(32, 2), (ushort)(channels * sizeof(short)));
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(34, 2), 16);
        Encoding.ASCII.GetBytes("data").CopyTo(header, 36);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40, 4), (uint)dataBytes);

        var pcm = new byte[dataBytes];
        var pcm16 = MemoryMarshal.Cast<byte, short>(pcm);

        for (var i = 0; i < samples.Length; i++)
            pcm16[i] = (short)MathF.Round(Math.Clamp(samples[i], -1f, 1f) * 32767f);

        using var stream = File.Create(path);
        stream.Write(header);
        stream.Write(pcm);
    }
}
