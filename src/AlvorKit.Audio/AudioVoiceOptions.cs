namespace AlvorKit;

/// <summary>Configures and starts miniaudio sound handles from <see cref="AudioPlayOptions"/>.</summary>
internal static unsafe class AudioVoiceOptions
{
    /// <summary>Initializes and starts a file or VFS-backed <see cref="MaSound"/> with pre-start spatial options.</summary>
    internal static bool TryStartPath(
        Ma ma,
        MaEngine* engine,
        AudioVfs files,
        string pathText,
        AudioPlayOptions options,
        out MaSound* sound,
        out string error)
    {
        sound = null;

        if (engine == null)
        {
            error = "Audio mixer is not open.";
            return false;
        }

        var config = ma.SoundConfigInit2(engine);
        var flags = MaSoundFlags.SoundFlagStream;

        if (!options.Spatialize)
            flags |= MaSoundFlags.SoundFlagNoSpatialization;

        if (options.Loop)
            flags |= MaSoundFlags.SoundFlagLooping;

        config.Flags = (uint)flags;

        if (options.Bus != null && options.Bus.Handle != null)
            config.PInitialAttachment = (nint)options.Bus.Handle;

        if (options.Loop)
        {
            if (options.LoopStartFrame > 0)
                config.LoopPointBegInPCMFrames = (ulong)options.LoopStartFrame;

            if (options.RangeEndFrame > 0)
                config.LoopPointEndInPCMFrames = (ulong)options.RangeEndFrame;
        }
        else if (options.RangeEndFrame > 0)
            config.RangeEndInPCMFrames = (ulong)options.RangeEndFrame;

        var path = Marshal.StringToCoTaskMemUTF8(pathText);
        config.PFilePath = path;
        var storage = (MaSound*)NativeMemory.AllocZeroed((nuint)sizeof(MaSound));
        var result = ma.SoundInitEx(engine, &config, storage);
        Marshal.FreeCoTaskMem(path);

        if (result != MaResult.Success)
        {
            NativeMemory.Free(storage);
            error = files.Failure ?? AudioMixer.FormatError(result, "open audio stream");
            return false;
        }

        ApplyPreStart(ma, storage, options);
        result = ma.SoundStart(storage);

        if (result != MaResult.Success)
        {
            ma.SoundUninit(storage);
            NativeMemory.Free(storage);
            error = AudioMixer.FormatError(result, "start audio stream");
            return false;
        }

        sound = storage;
        error = "";
        return true;
    }

    /// <summary>Configures gain, pan, pitch, and pre-start 3D spatial parameters on <paramref name="sound"/>.</summary>
    internal static void ApplyPreStart(Ma ma, MaSound* sound, AudioPlayOptions options)
    {
        ma.SoundSetVolume(sound, options.Volume);

        if (options.SpatialOptions is { } spatial)
        {
            ma.SoundSetPosition(sound, spatial.InitialPosition.X, spatial.InitialPosition.Y, spatial.InitialPosition.Z);
            ma.SoundSetMinDistance(sound, spatial.MinDistance);
            ma.SoundSetMaxDistance(sound, spatial.MaxDistance);
            ma.SoundSetRolloff(sound, spatial.Rolloff);
            ma.SoundSetAttenuationModel(sound, spatial.AttenuationModel);
        }
        else if (options.Pan != 0f)
            ma.SoundSetPan(sound, options.Pan);

        if (options.Pitch != 1f)
            ma.SoundSetPitch(sound, options.Pitch);
    }

    /// <summary>Queries the current cursor position of <paramref name="sound"/> in seconds.</summary>
    internal static float GetCursorSeconds(Ma ma, MaSound* sound)
    {
        if (sound == null)
            return 0f;

        var cursor = 0f;
        return ma.SoundGetCursorInSeconds(sound, (nint)(&cursor)) == MaResult.Success ? cursor : 0f;
    }
}
