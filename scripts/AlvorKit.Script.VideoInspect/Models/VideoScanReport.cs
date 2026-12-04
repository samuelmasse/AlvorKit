namespace AlvorKit;

/// <summary>Automated QA scan summary for one recording.</summary>
internal readonly record struct VideoScanReport(
    string MediaPath,
    long VideoFrames,
    double VideoDurationSeconds,
    long AudioFrames,
    double AudioDurationSeconds,
    double AvDeltaSeconds,
    long BlackFrames,
    long NearBlackFrames,
    long FlashFrames,
    long DuplicateFrames,
    long FlickerSpikes,
    long ClippedAudioSamples,
    double PeakAudio,
    double AverageRmsDb,
    int SilentAudioBuckets,
    VideoAnomalySpan[] Spans);
