namespace AlvorKit;

/// <summary>Opens a seekable <see cref="IPcmStream"/> on miniaudio's resource worker thread.</summary>
public delegate bool PcmStreamOpener([NotNullWhen(true)] out IPcmStream? stream, out string error);
