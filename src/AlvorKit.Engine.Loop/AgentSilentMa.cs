namespace AlvorKit;

/// <summary>Forwards miniaudio calls while preventing agent runs from opening a real audio output device.</summary>
internal unsafe class AgentSilentMa(Ma inner) : MaWrapper(inner), IOfflineAudioSinkHost
{
    private IPcmAudioSink? offlineSink;

    /// <inheritdoc />
    public IPcmAudioSink? OfflineSink
    {
        get => offlineSink;
        set => offlineSink = value;
    }

    /// <inheritdoc />
    public override MaResult ContextInit(nint backends, uint backendCount, MaContextConfig* pConfig, MaContext* pContext)
    {
        var backend = MaBackendKind.BackendNull;
        return Inner.ContextInit((nint)(&backend), 1, pConfig, pContext);
    }

    /// <inheritdoc />
    public override MaResult DeviceInit(MaContext* pContext, MaDeviceConfig* pConfig, MaDevice* pDevice)
    {
        if (pContext != null)
            return Inner.DeviceInit(pContext, pConfig, pDevice);

        var backend = MaBackendKind.BackendNull;
        return Inner.DeviceInitEx((nint)(&backend), 1, null, pConfig, pDevice);
    }

    /// <inheritdoc />
    public override MaResult DeviceInitEx(
        nint backends,
        uint backendCount,
        MaContextConfig* pContextConfig,
        MaDeviceConfig* pConfig,
        MaDevice* pDevice)
    {
        var backend = MaBackendKind.BackendNull;
        return Inner.DeviceInitEx((nint)(&backend), 1, pContextConfig, pConfig, pDevice);
    }

    /// <inheritdoc />
    public override MaResult EngineInit(MaEngineConfig* pConfig, MaEngine* pEngine)
    {
        var silentConfig = pConfig == null ? Inner.EngineConfigInit() : *pConfig;
        silentConfig.PContext = null;
        silentConfig.PDevice = null;
        silentConfig.NoDevice = 1;
        return Inner.EngineInit(&silentConfig, pEngine);
    }
}
