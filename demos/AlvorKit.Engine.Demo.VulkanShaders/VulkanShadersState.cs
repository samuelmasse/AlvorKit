namespace AlvorKit;

/// <summary>Demonstrates build-time Slang compilation across loose multi-API files, shared imports, and embedded SPIR-V with zero runtime slang.dll.</summary>
[Root]
internal unsafe class VulkanShadersState(
    Log log,
    RootVk vkLayer,
    VulkanFrameContext frameContext,
    VulkanGraphicsSession session,
    RootInputActions actions,
    RootScreen screen,
    RootBackbuffer backbuffer,
    RootCanvas canvas,
    RootCube cube,
    RootSprites sprites,
    RootRoboto roboto,
    RootText text,
    RootMetrics metrics) : State
{
    private const string EmbeddedDiamondResource = "res/shaders/OrbitDiamond.spv";

    private readonly Camera3D camera = new();
    private readonly Perspective3D perspective = new();
    private SceneResources gpu;
    private ArtifactInventory inventory;
    private float elapsed = 0.75f;
    private bool paused;
    private bool sunsetPreset;
    private DemoInput controls;

    /// <summary>Loads precompiled SPIR-V from disk and assembly resources, builds all three Vulkan pipelines, and audits loaded modules.</summary>
    public override void Load()
    {
        actions.DefineContext("Demo", InputPriority.Gameplay);
        controls = new(
            actions.DefineDigital("Demo", "Exit", "Exit", InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("Demo", "TogglePause", "Pause", InputBinding.Key(Keys.Space)),
            actions.DefineDigital("Demo", "PresetCobalt", "Cobalt Preset", InputBinding.Key(Keys.D1)),
            actions.DefineDigital("Demo", "PresetSunset", "Sunset Preset", InputBinding.Key(Keys.D2)));

        var layer = new VkLayer(vkLayer);
        var shaderDir = Path.Combine(AppContext.BaseDirectory, "res", "shaders");

        var backdropSpirv = File.ReadAllBytes(Path.Combine(shaderDir, "Backdrop.spv"));
        var litCubeSpirv = File.ReadAllBytes(Path.Combine(shaderDir, "LitCube.spv"));
        var diamondSpirv = LoadEmbeddedBytes(EmbeddedDiamondResource);

        inventory = InspectArtifacts(shaderDir, backdropSpirv.Length, litCubeSpirv.Length, diamondSpirv.Length);

        var cubeVertices = BuildCubeVertices(cube);
        var cubeIndices = BuildQuadIndices(6);
        var cubeVb = UploadBuffer(layer, cubeVertices.AsSpan(), VkBufferUsageFlags.VertexBuffer);
        var cubeIb = UploadBuffer(layer, cubeIndices.AsSpan(), VkBufferUsageFlags.IndexBuffer);

        var diamondVertices = BuildOctahedronVertices(0.32f);
        var diamondVb = UploadBuffer(layer, diamondVertices.AsSpan(), VkBufferUsageFlags.VertexBuffer);

        var (backdropLayout, backdropPipeline) = CreateBackdropPipeline(layer, frameContext, backdropSpirv);
        var (cubeSetLayout, cubePool, cubeUbos, cubeSets, cubeLayout, cubePipeline) = CreateLitCubePipeline(layer, frameContext, litCubeSpirv);
        var (diamondLayout, diamondPipeline) = CreateDiamondPipeline(layer, frameContext, diamondSpirv);

        gpu = new(
            layer,
            cubeVb,
            cubeIb,
            (uint)cubeIndices.Length,
            diamondVb,
            (uint)diamondVertices.Length,
            backdropLayout,
            backdropPipeline,
            cubeSetLayout,
            cubePool,
            cubeUbos,
            cubeSets,
            cubeLayout,
            cubePipeline,
            diamondLayout,
            diamondPipeline);

        camera.Offset = (0f, 1.55f, 4.3f);
        camera.Rotation = (0f, -0.34f, 0f);
        screen.Size = (1040u, 640u);
        screen.IsVisible = true;

        log.Info(
            $"VulkanShaders loaded: Backdrop.spv={inventory.BackdropBytes}B, LitCube.spv={inventory.CubeBytes}B, " +
            $"OrbitDiamond.spv(embedded)={inventory.DiamondBytes}B, slangLoaded={inventory.SlangDllLoaded}.");
    }

    /// <summary>Releases all demo-owned Vulkan pipelines and buffers.</summary>
    public override void Unload()
    {
        gpu.Layer?.Dispose();
        log.Info($"VulkanShaders exiting (validation errors: {session.ValidationErrorCount}).");
    }

    /// <summary>Advances animation time and handles demo actions.</summary>
    public override void Update(double delta)
    {
        if (controls.Exit.WasPressed)
        {
            screen.Close();
            return;
        }

        if (controls.TogglePause.WasPressed)
            paused = !paused;

        if (controls.PresetCobalt.WasPressed)
            sunsetPreset = false;

        if (controls.PresetSunset.WasPressed)
            sunsetPreset = true;

        if (!paused)
            elapsed += (float)delta;
    }

    /// <summary>Draws the procedural backdrop, Blinn-Phong lit cube, and two embedded-shader orbiting crystals.</summary>
    public override void Render()
    {
        backbuffer.Clear((0.03f, 0.05f, 0.09f, 1.0f));

        if (!frameContext.IsFrameActive || gpu.Layer == null)
            return;

        camera.ComputeVectors();
        perspective.ComputeMatrix(canvas.Size, camera, ProjectionDepthRange.ZeroToOne);
        var viewProj = perspective.Projection * perspective.View;

        var horizon = sunsetPreset ? new Vec4(0.38f, 0.16f, 0.24f, 1f) : new Vec4(0.08f, 0.20f, 0.36f, 1f);
        var zenith = sunsetPreset ? new Vec4(0.06f, 0.05f, 0.14f, 1f) : new Vec4(0.02f, 0.04f, 0.10f, 1f);
        var rimColor = sunsetPreset ? new Vec4(1.0f, 0.56f, 0.30f, 1f) : new Vec4(0.32f, 0.82f, 1.0f, 1f);
        var lightDir = Vec3.Normalize(sunsetPreset ? (-0.7f, 0.55f, 0.8f) : (0.65f, 0.85f, 0.7f));

        var cubeModel = Mat4.CreateRotationY(elapsed * 0.85f) * Mat4.CreateRotationX(elapsed * 0.52f);
        var uniforms = new CubeUniforms(
            viewProj * cubeModel,
            cubeModel,
            (camera.Offset.X, camera.Offset.Y, camera.Offset.Z, 1f),
            (lightDir.X, lightDir.Y, lightDir.Z, 0f),
            rimColor);

        var slot = frameContext.FrameIndex % gpu.CubeUbos.Length;
        *(CubeUniforms*)gpu.CubeUbos[slot].MappedPointer = uniforms;

        var vk = vkLayer.Vk;
        var cmd = frameContext.CommandBuffer;
        var extent = frameContext.Extent;
        frameContext.EnsureColorAttachmentLayout();
        frameContext.EnsureDepthAttachmentLayout();

        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = frameContext.ColorImageView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };
        var depthAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = frameContext.DepthImageView,
            ImageLayout = VkImageLayout.DepthAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Load,
            StoreOp = VkAttachmentStoreOp.Store,
        };
        var renderingInfo = new VkRenderingInfo
        {
            RenderArea = new() { Offset = default, Extent = extent },
            LayerCount = 1,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorAttachment,
            PDepthAttachment = &depthAttachment,
        };

        vk.CmdBeginRendering(cmd, &renderingInfo);

        var viewport = new VkViewport
        {
            X = 0f,
            Y = extent.Height,
            Width = extent.Width,
            Height = -(float)extent.Height,
            MinDepth = 0f,
            MaxDepth = 1f,
        };
        var scissor = new VkRect2D { Offset = default, Extent = extent };
        vk.CmdSetViewport(cmd, 0, 1, &viewport);
        vk.CmdSetScissor(cmd, 0, 1, &scissor);

        // Pass 1: Procedural fullscreen backdrop compiled from Backdrop.slang (import Lighting).
        var backdropPush = new BackdropPush(horizon, zenith, (elapsed, 0f, 0f, 0f));
        vk.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, gpu.BackdropPipeline);
        vk.CmdPushConstants(
            cmd,
            gpu.BackdropLayout,
            VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment,
            0,
            (uint)sizeof(BackdropPush),
            &backdropPush);
        vk.CmdDraw(cmd, 3, 1, 0, 0);

        // Pass 2: Lit cube compiled from LitCube.slang (import Lighting + ConstantBuffer<CubeUniforms>).
        vk.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, gpu.CubePipeline);
        var set = gpu.CubeSets[slot];
        vk.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, gpu.CubeLayout, 0, 1, &set, 0, null);
        var cubeVb = gpu.CubeVertexBuffer.Buffer;
        ulong offset = 0;
        vk.CmdBindVertexBuffers(cmd, 0, 1, &cubeVb, &offset);
        vk.CmdBindIndexBuffer(cmd, gpu.CubeIndexBuffer.Buffer, 0, VkIndexType.Uint32);
        vk.CmdDrawIndexed(cmd, gpu.CubeIndexCount, 1, 0, 0, 0);

        // Pass 3: Two orbiting crystals using OrbitDiamond.spv (per-file Targets="SpirV" Delivery="Embedded").
        vk.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, gpu.DiamondPipeline);
        var diamondVb = gpu.DiamondVertexBuffer.Buffer;
        vk.CmdBindVertexBuffers(cmd, 0, 1, &diamondVb, &offset);

        DrawOrbitDiamond(vk, cmd, viewProj, elapsed * 1.35f, 1.85f, 0.35f, sunsetPreset ? (1.0f, 0.72f, 0.30f, 1f) : (0.35f, 0.88f, 1.0f, 1f));
        DrawOrbitDiamond(vk, cmd, viewProj, elapsed * 1.35f + MathF.PI, 1.85f, -0.35f, sunsetPreset ? (0.98f, 0.38f, 0.55f, 1f) : (0.55f, 0.96f, 0.65f, 1f));

        vk.CmdEndRendering(cmd);
        frameContext.MarkRendered();
    }

    /// <summary>Draws the status HUD verifying build-time artifacts and absence of runtime slang.dll.</summary>
    public override void Draw()
    {
        var titleFont = roboto[22];
        var bodyFont = roboto[15];

        sprites.Batch.Draw((18f, 18f), (996f, 162f), (0.04f, 0.06f, 0.10f, 0.84f));
        sprites.Batch.Write(titleFont, "AlvorKit Build-Time Slang Shaders", (32f, 26f), (0.96f, 0.98f, 1f, 1f));

        sprites.Batch.Write(
            bodyFont,
            text.Format(
                "Loaded SPIR-V: Backdrop.spv ({0} B) + LitCube.spv ({1} B) from disk | OrbitDiamond.spv ({2} B) embedded",
                inventory.BackdropBytes,
                inventory.CubeBytes,
                inventory.DiamondBytes),
            (32f, 60f),
            (0.78f, 0.88f, 0.98f, 1f));

        sprites.Batch.Write(
            bodyFont,
            text.Format(
                "Multi-API files in res/shaders/: {0} .spv, {1} .metal, {2} .wgsl, {3} .dxil (shared import Lighting.slang)",
                inventory.SpvFiles,
                inventory.MetalFiles,
                inventory.WgslFiles,
                inventory.DxilFiles),
            (32f, 84f),
            (0.76f, 0.90f, 0.84f, 1f));

        sprites.Batch.Write(
            bodyFont,
            text.Format(
                "Runtime slang.dll loaded: {0}  |  Validation errors: {1}  |  Frame: {2}",
                inventory.SlangDllLoaded ? "YES" : "NO",
                session.ValidationErrorCount,
                metrics.Frame.Ticks),
            (32f, 110f),
            !inventory.SlangDllLoaded && session.ValidationErrorCount == 0
                ? (0.44f, 0.96f, 0.62f, 1f)
                : (1.0f, 0.42f, 0.42f, 1f));

        sprites.Batch.Write(
            bodyFont,
            sunsetPreset
                ? "Preset: Sunset  |  [1] Cobalt  [2] Sunset  [Space] Pause  [Esc] Exit"
                : "Preset: Cobalt  |  [1] Cobalt  [2] Sunset  [Space] Pause  [Esc] Exit",
            (32f, 138f),
            (0.84f, 0.86f, 0.92f, 1f));
    }

    private void DrawOrbitDiamond(Vk vk, VkCommandBuffer cmd, Mat4 viewProj, float orbitAngle, float radius, float heightOffset, Vec4 glowColor)
    {
        var x = MathF.Cos(orbitAngle) * radius;
        var z = MathF.Sin(orbitAngle) * radius;
        var y = MathF.Sin(orbitAngle * 2f) * 0.25f + heightOffset;
        var model = Mat4.CreateTranslation((x, y, z)) * Mat4.CreateRotationY(-orbitAngle * 2f) * Mat4.CreateRotationZ(0.45f);
        var push = new DiamondPush(viewProj * model, glowColor);
        vk.CmdPushConstants(
            cmd,
            gpu.DiamondLayout,
            VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment,
            0,
            (uint)sizeof(DiamondPush),
            &push);
        vk.CmdDraw(cmd, gpu.DiamondVertexCount, 1, 0, 0);
    }

    private static byte[] LoadEmbeddedBytes(string resourceName)
    {
        using var stream = typeof(VulkanShadersState).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded shader resource '{resourceName}'.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static ArtifactInventory InspectArtifacts(string shaderDir, int backdropBytes, int cubeBytes, int diamondBytes)
    {
        var spv = Directory.Exists(shaderDir) ? Directory.GetFiles(shaderDir, "*.spv").Length : 0;
        var metal = Directory.Exists(shaderDir) ? Directory.GetFiles(shaderDir, "*.metal").Length : 0;
        var wgsl = Directory.Exists(shaderDir) ? Directory.GetFiles(shaderDir, "*.wgsl").Length : 0;
        var dxil = Directory.Exists(shaderDir) ? Directory.GetFiles(shaderDir, "*.dxil").Length : 0;

        var slangLoaded = false;

        foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
        {
            if (module.ModuleName.Contains("slang", StringComparison.OrdinalIgnoreCase))
            {
                slangLoaded = true;
                break;
            }
        }

        return new(backdropBytes, cubeBytes, diamondBytes, spv, metal, wgsl, dxil, slangLoaded);
    }

    private static VulkanBuffer UploadBuffer<T>(VkLayer layer, ReadOnlySpan<T> data, VkBufferUsageFlags usage) where T : unmanaged
    {
        var byteCount = data.Length * sizeof(T);
        var buffer = layer.CreateBuffer((ulong)byteCount, usage, VulkanMemoryUsage.CpuToGpu);
        MemoryMarshal.AsBytes(data).CopyTo(new Span<byte>((void*)buffer.MappedPointer, byteCount));
        return buffer;
    }

    private static LitVertex[] BuildCubeVertices(RootCube cube) =>
    [
        .. Face(cube.Front.Quad, (0.95f, 0.42f, 0.36f)),
        .. Face(cube.Back.Quad, (0.30f, 0.82f, 0.64f)),
        .. Face(cube.Top.Quad, (0.40f, 0.70f, 0.98f)),
        .. Face(cube.Bottom.Quad, (0.86f, 0.64f, 0.28f)),
        .. Face(cube.Left.Quad, (0.82f, 0.44f, 0.92f)),
        .. Face(cube.Right.Quad, (0.96f, 0.86f, 0.36f)),
    ];

    private static LitVertex[] Face(Quad3 quad, Vec3 color)
    {
        var normal = Vec3.Normalize(quad.TopLeft + quad.TopRight + quad.BottomLeft + quad.BottomRight);
        return
        [
            new(quad.TopLeft, normal, color),
            new(quad.TopRight, normal, color),
            new(quad.BottomLeft, normal, color),
            new(quad.BottomRight, normal, color),
        ];
    }

    private static uint[] BuildQuadIndices(int quadCount)
    {
        var result = new uint[quadCount * 6];
        uint v = 0;

        for (var i = 0; i < result.Length; i += 6)
        {
            result[i] = v + 2;
            result[i + 1] = v + 3;
            result[i + 2] = v + 1;
            result[i + 3] = v + 1;
            result[i + 4] = v;
            result[i + 5] = v + 2;
            v += 4;
        }

        return result;
    }

    private static DiamondVertex[] BuildOctahedronVertices(float radius)
    {
        var top = new Vec3(0f, radius, 0f);
        var bottom = new Vec3(0f, -radius, 0f);
        var px = new Vec3(radius, 0f, 0f);
        var nx = new Vec3(-radius, 0f, 0f);
        var pz = new Vec3(0f, 0f, radius);
        var nz = new Vec3(0f, 0f, -radius);

        var vertices = new List<DiamondVertex>(24);
        AddOutwardTriangle(vertices, top, pz, px);
        AddOutwardTriangle(vertices, top, px, nz);
        AddOutwardTriangle(vertices, top, nz, nx);
        AddOutwardTriangle(vertices, top, nx, pz);
        AddOutwardTriangle(vertices, bottom, px, pz);
        AddOutwardTriangle(vertices, bottom, nz, px);
        AddOutwardTriangle(vertices, bottom, nx, nz);
        AddOutwardTriangle(vertices, bottom, pz, nx);
        return [.. vertices];
    }

    private static void AddOutwardTriangle(List<DiamondVertex> dst, Vec3 a, Vec3 b, Vec3 c)
    {
        var cross = Vec3.Cross(b - a, c - a);

        if (Vec3.Dot(cross, a + b + c) < 0f)
            (b, c) = (c, b);

        var normal = Vec3.Normalize(Vec3.Cross(b - a, c - a));
        dst.Add(new(a, normal));
        dst.Add(new(b, normal));
        dst.Add(new(c, normal));
    }

    private static (VkPipelineLayout Layout, VkPipeline Pipeline) CreateBackdropPipeline(
        VkLayer layer,
        VulkanFrameContext ctx,
        ReadOnlySpan<byte> spirv)
    {
        var module = layer.CreateShaderModule(spirv);
        var pushRange = new VkPushConstantRange
        {
            StageFlags = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment,
            Offset = 0,
            Size = (uint)sizeof(BackdropPush),
        };
        var layoutInfo = new VkPipelineLayoutCreateInfo { PushConstantRangeCount = 1, PPushConstantRanges = &pushRange };
        var layout = layer.CreatePipelineLayout(in layoutInfo);

        ReadOnlySpan<byte> vEntry = "vertexMain\0"u8;
        ReadOnlySpan<byte> fEntry = "fragmentMain\0"u8;

        fixed (byte* pV = vEntry)
        fixed (byte* pF = fEntry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = module, PName = pV };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = module, PName = pF };

            var vInput = new VkPipelineVertexInputStateCreateInfo();
            var assembly = new VkPipelineInputAssemblyStateCreateInfo { Topology = VkPrimitiveTopology.TriangleList };
            var viewportState = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
            var raster = new VkPipelineRasterizationStateCreateInfo
            {
                PolygonMode = VkPolygonMode.Fill,
                CullMode = VkCullModeFlags.None,
                FrontFace = VkFrontFace.CounterClockwise,
                LineWidth = 1f,
            };
            var multisample = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = VkSampleCountFlags.Vk1 };
            var depth = new VkPipelineDepthStencilStateCreateInfo
            {
                DepthTestEnable = VkBool32.False,
                DepthWriteEnable = VkBool32.False,
            };
            var blendAttach = new VkPipelineColorBlendAttachmentState
            {
                ColorWriteMask = VkColorComponentFlags.R | VkColorComponentFlags.G | VkColorComponentFlags.B | VkColorComponentFlags.A,
            };
            var blend = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, PAttachments = &blendAttach };
            var dyn = stackalloc VkDynamicState[2];
            dyn[0] = VkDynamicState.Viewport;
            dyn[1] = VkDynamicState.Scissor;
            var dynState = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, PDynamicStates = dyn };
            var colorFmt = ctx.ColorFormat;
            var rendering = new VkPipelineRenderingCreateInfo
            {
                ColorAttachmentCount = 1,
                PColorAttachmentFormats = &colorFmt,
                DepthAttachmentFormat = ctx.DepthFormat,
            };

            var info = new VkGraphicsPipelineCreateInfo
            {
                PNext = &rendering,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vInput,
                PInputAssemblyState = &assembly,
                PViewportState = &viewportState,
                PRasterizationState = &raster,
                PMultisampleState = &multisample,
                PDepthStencilState = &depth,
                PColorBlendState = &blend,
                PDynamicState = &dynState,
                Layout = layout,
            };

            var pipeline = layer.CreateGraphicsPipeline(in info);
            layer.Retire(module);
            return (layout, pipeline);
        }
    }

    private static (
        VkDescriptorSetLayout SetLayout,
        VkDescriptorPool Pool,
        VulkanBuffer[] Ubos,
        VkDescriptorSet[] Sets,
        VkPipelineLayout Layout,
        VkPipeline Pipeline)
        CreateLitCubePipeline(VkLayer layer, VulkanFrameContext ctx, ReadOnlySpan<byte> spirv)
    {
        var module = layer.CreateShaderModule(spirv);
        var binding = new VkDescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorType = VkDescriptorType.UniformBuffer,
            DescriptorCount = 1,
            StageFlags = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment,
        };
        var setLayoutInfo = new VkDescriptorSetLayoutCreateInfo { BindingCount = 1, PBindings = &binding };
        var setLayout = layer.CreateDescriptorSetLayout(in setLayoutInfo);

        var frameCount = VulkanGraphicsSession.FramesInFlight;
        var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.UniformBuffer, DescriptorCount = (uint)frameCount };
        var poolInfo = new VkDescriptorPoolCreateInfo { MaxSets = (uint)frameCount, PoolSizeCount = 1, PPoolSizes = &poolSize };
        var pool = layer.CreateDescriptorPool(in poolInfo);

        var ubos = new VulkanBuffer[frameCount];
        var sets = new VkDescriptorSet[frameCount];

        for (var i = 0; i < frameCount; i++)
        {
            ubos[i] = layer.CreateBuffer((ulong)sizeof(CubeUniforms), VkBufferUsageFlags.UniformBuffer, VulkanMemoryUsage.CpuToGpu);
            var allocInfo = new VkDescriptorSetAllocateInfo { DescriptorPool = pool, DescriptorSetCount = 1, PSetLayouts = &setLayout };
            VkDescriptorSet set = default;
            layer.Vk.AllocateDescriptorSets(layer.Device, &allocInfo, &set).EnsureSuccess("vkAllocateDescriptorSets");
            sets[i] = set;

            var bufInfo = new VkDescriptorBufferInfo
            {
                Buffer = ubos[i].Buffer,
                Offset = 0,
                Range = (ulong)sizeof(CubeUniforms),
            };
            var write = new VkWriteDescriptorSet
            {
                DstSet = set,
                DstBinding = 0,
                DescriptorCount = 1,
                DescriptorType = VkDescriptorType.UniformBuffer,
                PBufferInfo = &bufInfo,
            };
            layer.Vk.UpdateDescriptorSets(layer.Device, 1, &write, 0, null);
        }

        var layoutInfo = new VkPipelineLayoutCreateInfo { SetLayoutCount = 1, PSetLayouts = &setLayout };
        var layout = layer.CreatePipelineLayout(in layoutInfo);

        ReadOnlySpan<byte> vEntry = "vertexMain\0"u8;
        ReadOnlySpan<byte> fEntry = "fragmentMain\0"u8;

        fixed (byte* pV = vEntry)
        fixed (byte* pF = fEntry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = module, PName = pV };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = module, PName = pF };

            var vBind = new VkVertexInputBindingDescription { Binding = 0, Stride = (uint)sizeof(LitVertex), InputRate = VkVertexInputRate.Vertex };
            var attrs = stackalloc VkVertexInputAttributeDescription[3];
            attrs[0] = new() { Location = 0, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 0 };
            attrs[1] = new() { Location = 1, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 12 };
            attrs[2] = new() { Location = 2, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 24 };

            var pipeline = Build3DPipeline(layer, ctx, layout, stages, &vBind, attrs, 3);
            layer.Retire(module);
            return (setLayout, pool, ubos, sets, layout, pipeline);
        }
    }

    private static (VkPipelineLayout Layout, VkPipeline Pipeline) CreateDiamondPipeline(
        VkLayer layer,
        VulkanFrameContext ctx,
        ReadOnlySpan<byte> spirv)
    {
        var module = layer.CreateShaderModule(spirv);
        var pushRange = new VkPushConstantRange
        {
            StageFlags = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment,
            Offset = 0,
            Size = (uint)sizeof(DiamondPush),
        };
        var layoutInfo = new VkPipelineLayoutCreateInfo { PushConstantRangeCount = 1, PPushConstantRanges = &pushRange };
        var layout = layer.CreatePipelineLayout(in layoutInfo);

        ReadOnlySpan<byte> vEntry = "vertexMain\0"u8;
        ReadOnlySpan<byte> fEntry = "fragmentMain\0"u8;

        fixed (byte* pV = vEntry)
        fixed (byte* pF = fEntry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = module, PName = pV };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = module, PName = pF };

            var vBind = new VkVertexInputBindingDescription { Binding = 0, Stride = (uint)sizeof(DiamondVertex), InputRate = VkVertexInputRate.Vertex };
            var attrs = stackalloc VkVertexInputAttributeDescription[2];
            attrs[0] = new() { Location = 0, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 0 };
            attrs[1] = new() { Location = 1, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 12 };

            var pipeline = Build3DPipeline(layer, ctx, layout, stages, &vBind, attrs, 2);
            layer.Retire(module);
            return (layout, pipeline);
        }
    }

    private static VkPipeline Build3DPipeline(
        VkLayer layer,
        VulkanFrameContext ctx,
        VkPipelineLayout layout,
        VkPipelineShaderStageCreateInfo* stages,
        VkVertexInputBindingDescription* vertexBinding,
        VkVertexInputAttributeDescription* attributes,
        uint attributeCount)
    {
        var vInput = new VkPipelineVertexInputStateCreateInfo
        {
            VertexBindingDescriptionCount = 1,
            PVertexBindingDescriptions = vertexBinding,
            VertexAttributeDescriptionCount = attributeCount,
            PVertexAttributeDescriptions = attributes,
        };
        var assembly = new VkPipelineInputAssemblyStateCreateInfo { Topology = VkPrimitiveTopology.TriangleList };
        var viewportState = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
        var raster = new VkPipelineRasterizationStateCreateInfo
        {
            PolygonMode = VkPolygonMode.Fill,
            CullMode = VkCullModeFlags.Back,
            FrontFace = VkFrontFace.CounterClockwise,
            LineWidth = 1f,
        };
        var multisample = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = VkSampleCountFlags.Vk1 };
        var depth = new VkPipelineDepthStencilStateCreateInfo
        {
            DepthTestEnable = VkBool32.True,
            DepthWriteEnable = VkBool32.True,
            DepthCompareOp = VkCompareOp.Less,
        };
        var blendAttach = new VkPipelineColorBlendAttachmentState
        {
            ColorWriteMask = VkColorComponentFlags.R | VkColorComponentFlags.G | VkColorComponentFlags.B | VkColorComponentFlags.A,
        };
        var blend = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, PAttachments = &blendAttach };
        var dyn = stackalloc VkDynamicState[2];
        dyn[0] = VkDynamicState.Viewport;
        dyn[1] = VkDynamicState.Scissor;
        var dynState = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, PDynamicStates = dyn };
        var colorFmt = ctx.ColorFormat;
        var rendering = new VkPipelineRenderingCreateInfo
        {
            ColorAttachmentCount = 1,
            PColorAttachmentFormats = &colorFmt,
            DepthAttachmentFormat = ctx.DepthFormat,
        };

        var info = new VkGraphicsPipelineCreateInfo
        {
            PNext = &rendering,
            StageCount = 2,
            PStages = stages,
            PVertexInputState = &vInput,
            PInputAssemblyState = &assembly,
            PViewportState = &viewportState,
            PRasterizationState = &raster,
            PMultisampleState = &multisample,
            PDepthStencilState = &depth,
            PColorBlendState = &blend,
            PDynamicState = &dynState,
            Layout = layout,
        };

        return layer.CreateGraphicsPipeline(in info);
    }

    private readonly record struct DemoInput(
        DigitalAction Exit,
        DigitalAction TogglePause,
        DigitalAction PresetCobalt,
        DigitalAction PresetSunset);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct LitVertex(Vec3 Position, Vec3 Normal, Vec3 Color);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct DiamondVertex(Vec3 Position, Vec3 Normal);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct BackdropPush(Vec4 HorizonColor, Vec4 ZenithColor, Vec4 TimeAndUnused);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CubeUniforms(Mat4 Mvp, Mat4 Model, Vec4 CameraPos, Vec4 LightDir, Vec4 RimColor);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct DiamondPush(Mat4 Mvp, Vec4 GlowColor);

    private readonly record struct ArtifactInventory(
        int BackdropBytes,
        int CubeBytes,
        int DiamondBytes,
        int SpvFiles,
        int MetalFiles,
        int WgslFiles,
        int DxilFiles,
        bool SlangDllLoaded);

    private readonly record struct SceneResources(
        VkLayer? Layer,
        VulkanBuffer CubeVertexBuffer,
        VulkanBuffer CubeIndexBuffer,
        uint CubeIndexCount,
        VulkanBuffer DiamondVertexBuffer,
        uint DiamondVertexCount,
        VkPipelineLayout BackdropLayout,
        VkPipeline BackdropPipeline,
        VkDescriptorSetLayout CubeSetLayout,
        VkDescriptorPool CubePool,
        VulkanBuffer[] CubeUbos,
        VkDescriptorSet[] CubeSets,
        VkPipelineLayout CubeLayout,
        VkPipeline CubePipeline,
        VkPipelineLayout DiamondLayout,
        VkPipeline DiamondPipeline);
}
