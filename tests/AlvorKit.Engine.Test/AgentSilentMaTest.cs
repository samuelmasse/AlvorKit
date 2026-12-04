namespace AlvorKit;

[TestClass]
public unsafe class AgentSilentMaTest
{
    /// <summary>Null engine configs are replaced with a no-device config before the real backend is called.</summary>
    [TestMethod]
    public void EngineInit_NullConfig_ForwardsNoDeviceConfig()
    {
        var inner = new CapturingMa();
        var ma = new AgentSilentMa(inner);
        var engine = default(MaEngine);

        var result = ma.EngineInit(null, &engine);

        Assert.AreEqual(MaResult.Success, result);
        Assert.IsFalse(inner.ReceivedNullEngineConfig);
        Assert.IsNotNull(inner.EngineConfig);
        Assert.AreEqual(1u, inner.EngineConfig.Value.NoDevice);
        Assert.IsTrue(inner.EngineConfig.Value.PContext == null);
        Assert.IsTrue(inner.EngineConfig.Value.PDevice == null);
    }

    /// <summary>Supplied engine configs are copied and silenced without mutating the caller-owned config.</summary>
    [TestMethod]
    public void EngineInit_CustomConfig_ForwardsCopiedNoDeviceConfig()
    {
        var inner = new CapturingMa();
        var ma = new AgentSilentMa(inner);
        var engine = default(MaEngine);
        var context = default(MaContext);
        var device = default(MaDevice);
        var config = new MaEngineConfig
        {
            Channels = 2,
            SampleRate = 48000,
            NoDevice = 0,
            PContext = &context,
            PDevice = &device
        };

        var result = ma.EngineInit(&config, &engine);

        Assert.AreEqual(MaResult.Success, result);
        Assert.AreEqual(0u, config.NoDevice);
        Assert.IsTrue(config.PContext == &context);
        Assert.IsTrue(config.PDevice == &device);
        Assert.IsNotNull(inner.EngineConfig);
        Assert.AreEqual(2u, inner.EngineConfig.Value.Channels);
        Assert.AreEqual(48000u, inner.EngineConfig.Value.SampleRate);
        Assert.AreEqual(1u, inner.EngineConfig.Value.NoDevice);
        Assert.IsTrue(inner.EngineConfig.Value.PContext == null);
        Assert.IsTrue(inner.EngineConfig.Value.PDevice == null);
    }

    /// <summary>Context and device initialization always force the MiniAudio null backend.</summary>
    [TestMethod]
    public void ContextAndDeviceInit_ForceNullBackend()
    {
        var inner = new CapturingMa();
        var ma = new AgentSilentMa(inner);
        var context = default(MaContext);
        var device = default(MaDevice);
        var deviceConfig = default(MaDeviceConfig);

        Assert.AreEqual(MaResult.Success, ma.ContextInit(0, 0, null, &context));
        Assert.AreEqual(MaBackendKind.BackendNull, inner.ContextBackend);
        Assert.AreEqual(1u, inner.ContextBackendCount);

        Assert.AreEqual(MaResult.Success, ma.DeviceInit(null, &deviceConfig, &device));
        Assert.AreEqual(MaBackendKind.BackendNull, inner.DeviceExBackend);
        Assert.AreEqual(1u, inner.DeviceExBackendCount);

        Assert.AreEqual(MaResult.Success, ma.DeviceInit(&context, &deviceConfig, &device));
        Assert.AreEqual(1, inner.DeviceInitWithContextCalls);

        inner.ResetBackends();

        Assert.AreEqual(MaResult.Success, ma.DeviceInitEx(0, 0, null, &deviceConfig, &device));
        Assert.AreEqual(MaBackendKind.BackendNull, inner.DeviceExBackend);
        Assert.AreEqual(1u, inner.DeviceExBackendCount);
    }

    /// <summary>Default RootLoop audio is silent for agent runs unless the silent-audio flag is disabled.</summary>
    [TestMethod]
    public void CreateAudioBackend_UsesSilentWrapperForAgentOrSilentEnvironment()
    {
        var oldAudioValue = Environment.GetEnvironmentVariable(RootLoop.AudioSilentEnvironmentVariable);
        var oldAgentValue = Environment.GetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(RootLoop.AudioSilentEnvironmentVariable, null);
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, null);
            Assert.IsInstanceOfType<MaBackend>(RootLoop.CreateAudioBackend());

            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, "1");
            Assert.IsInstanceOfType<AgentSilentMa>(RootLoop.CreateAudioBackend());

            Environment.SetEnvironmentVariable(RootLoop.AudioSilentEnvironmentVariable, "0");
            Assert.IsInstanceOfType<MaBackend>(RootLoop.CreateAudioBackend());

            Environment.SetEnvironmentVariable(RootLoop.AudioSilentEnvironmentVariable, "1");
            Assert.IsInstanceOfType<AgentSilentMa>(RootLoop.CreateAudioBackend());
        }
        finally
        {
            Environment.SetEnvironmentVariable(RootLoop.AudioSilentEnvironmentVariable, oldAudioValue);
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, oldAgentValue);
        }
    }

    /// <summary>Verifies AgentSilentMa stores and clears an offline PCM audio sink host reference.</summary>
    [TestMethod]
    public void AgentSilentMa_OfflineSink_StoresAndClearsSink()
    {
        var ma = new AgentSilentMa(new CapturingMa());
        var sink = new NullPcmSink();
        Assert.IsNull(ma.OfflineSink);
        ma.OfflineSink = sink;
        Assert.AreSame(sink, ma.OfflineSink);
        ma.OfflineSink = null;
        Assert.IsNull(ma.OfflineSink);
    }

    private class NullPcmSink : IPcmAudioSink
    {
        public void WriteSamples(ReadOnlySpan<float> interleavedSamples, int frameCount, int sampleRate, int channels) { }
    }

    private class CapturingMa : Ma
    {
        private MaEngineConfig? engineConfig;
        private bool receivedNullEngineConfig;
        private MaBackendKind contextBackend;
        private uint contextBackendCount;
        private MaBackendKind deviceExBackend;
        private uint deviceExBackendCount;
        private int deviceInitWithContextCalls;

        public MaEngineConfig? EngineConfig => engineConfig;
        public bool ReceivedNullEngineConfig => receivedNullEngineConfig;
        public MaBackendKind ContextBackend => contextBackend;
        public uint ContextBackendCount => contextBackendCount;
        public MaBackendKind DeviceExBackend => deviceExBackend;
        public uint DeviceExBackendCount => deviceExBackendCount;
        public int DeviceInitWithContextCalls => deviceInitWithContextCalls;

        public void ResetBackends()
        {
            contextBackend = default;
            contextBackendCount = 0;
            deviceExBackend = default;
            deviceExBackendCount = 0;
        }

        public override MaEngineConfig EngineConfigInit() => default;

        public override MaResult ContextInit(nint backends, uint backendCount, MaContextConfig* pConfig, MaContext* pContext)
        {
            contextBackendCount = backendCount;
            contextBackend = backends != 0 && backendCount > 0 ? *(MaBackendKind*)backends : default;
            return MaResult.Success;
        }

        public override MaResult DeviceInit(MaContext* pContext, MaDeviceConfig* pConfig, MaDevice* pDevice)
        {
            if (pContext != null)
                deviceInitWithContextCalls++;

            return MaResult.Success;
        }

        public override MaResult DeviceInitEx(
            nint backends,
            uint backendCount,
            MaContextConfig* pContextConfig,
            MaDeviceConfig* pConfig,
            MaDevice* pDevice)
        {
            deviceExBackendCount = backendCount;
            deviceExBackend = backends != 0 && backendCount > 0 ? *(MaBackendKind*)backends : default;
            return MaResult.Success;
        }

        public override MaResult EngineInit(MaEngineConfig* pConfig, MaEngine* pEngine)
        {
            receivedNullEngineConfig = pConfig == null;
            engineConfig = pConfig == null ? null : *pConfig;
            return MaResult.Success;
        }
    }
}
