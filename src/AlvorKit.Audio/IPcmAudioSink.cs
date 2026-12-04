namespace AlvorKit;

/// <summary>Receives interleaved floating-point PCM frames rendered offline by an <see cref="AudioMixer"/>.</summary>
public interface IPcmAudioSink
{
    /// <summary>Consumes interleaved floating-point PCM samples for <paramref name="frames"/> audio frames.</summary>
    void WriteSamples(ReadOnlySpan<float> samples, int frames, int sampleRate, int channels);
}
