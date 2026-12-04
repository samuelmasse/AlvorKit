namespace AlvorKit;

/// <summary>Exposes an optional host-scoped offline PCM sink tapped by silent mixers on this backend.</summary>
public interface IOfflineAudioSinkHost
{
    /// <summary>Gets or sets the active offline PCM sink receiving rendered audio frames.</summary>
    IPcmAudioSink? OfflineSink { get; set; }
}
