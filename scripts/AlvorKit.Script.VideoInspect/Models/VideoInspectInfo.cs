namespace AlvorKit;

/// <summary>Media stream summary including exact decoded counts, A/V sync delta, and sidecar marker count.</summary>
internal readonly record struct VideoInspectInfo(
    string MediaPath,
    int Width,
    int Height,
    double Fps,
    double ContainerDurationSeconds,
    long VideoFrames,
    double VideoDurationSeconds,
    bool HasAudio,
    int AudioSampleRate,
    int AudioChannels,
    long AudioFrames,
    double AudioDurationSeconds,
    double AvDeltaSeconds,
    string TimelinePath,
    int MarkerCount);
