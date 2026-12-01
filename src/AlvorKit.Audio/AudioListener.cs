namespace AlvorKit;

/// <summary>Controls one 3D listener pose on an <see cref="AudioMixer"/>.</summary>
public readonly unsafe struct AudioListener(Ma ma, MaEngine* engine, uint index)
{
    private readonly Ma ma = ma;
    private readonly MaEngine* engine = engine;
    private readonly uint index = index;

    /// <summary>Gets the zero-based miniaudio listener slot index.</summary>
    public uint Index => index;

    /// <summary>Sets listener position, forward direction, and world up vector in one call.</summary>
    public void SetPose(Vec3 position, Vec3 forward, Vec3 up)
    {
        if (engine == null)
            return;

        ma.EngineListenerSetPosition(engine, index, position.X, position.Y, position.Z);
        ma.EngineListenerSetDirection(engine, index, forward.X, forward.Y, forward.Z);
        ma.EngineListenerSetWorldUp(engine, index, up.X, up.Y, up.Z);
    }

    /// <summary>Sets the listener's 3D world position.</summary>
    public void SetPosition(Vec3 position)
    {
        if (engine != null)
            ma.EngineListenerSetPosition(engine, index, position.X, position.Y, position.Z);
    }

    /// <summary>Sets the listener's forward direction.</summary>
    public void SetDirection(Vec3 direction)
    {
        if (engine != null)
            ma.EngineListenerSetDirection(engine, index, direction.X, direction.Y, direction.Z);
    }

    /// <summary>Sets the listener's world up axis.</summary>
    public void SetWorldUp(Vec3 up)
    {
        if (engine != null)
            ma.EngineListenerSetWorldUp(engine, index, up.X, up.Y, up.Z);
    }

    /// <summary>Sets the listener's 3D velocity for Doppler effects.</summary>
    public void SetVelocity(Vec3 velocity)
    {
        if (engine != null)
            ma.EngineListenerSetVelocity(engine, index, velocity.X, velocity.Y, velocity.Z);
    }

    /// <summary>Enables or disables this listener slot.</summary>
    public void SetEnabled(bool enabled)
    {
        if (engine != null)
            ma.EngineListenerSetEnabled(engine, index, enabled);
    }
}
