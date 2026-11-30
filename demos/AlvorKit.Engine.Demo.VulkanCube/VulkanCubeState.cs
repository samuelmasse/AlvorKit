namespace AlvorKit;

/// <summary>Renders a 3D textured spinning cube directly through RootVk + Slang alongside a shared RootSprites/RootRoboto HUD.</summary>
[Root]
internal unsafe class VulkanCubeState(
    Log log,
    RootVk vkLayer,
    VulkanFrameContext frameContext,
    VulkanGraphicsSession session,
    IGraphics2DBackend graphics2D,
    RootKeyboard keyboard,
    RootScreen screen,
    RootBackbuffer backbuffer,
    RootCanvas canvas,
    RootCube cube,
    RootSprites sprites,
    RootRoboto roboto,
    RootText text,
    RootMetrics metrics) : State
{
    private const string CubeShader = """
        struct VsIn
        {
            [[vk::location(0)]] float3 position : POSITION;
            [[vk::location(1)]] float3 color : COLOR;
            [[vk::location(2)]] float2 texCoord : TEXCOORD0;
        };

        struct VsOut
        {
            float4 position : SV_Position;
            float3 color : COLOR;
            float2 texCoord : TEXCOORD0;
        };

        struct PushConstants
        {
            column_major float4x4 mvp;
        };

        [[vk::push_constant]]
        PushConstants pc;

        [[vk::binding(0, 0)]]
        Sampler2D cubeTexture;

        [shader("vertex")]
        VsOut vertexMain(VsIn input)
        {
            VsOut output;
            output.position = mul(pc.mvp, float4(input.position, 1.0));
            output.color = input.color;
            output.texCoord = input.texCoord;
            return output;
        }

        [shader("fragment")]
        float4 fragmentMain(VsOut input) : SV_Target
        {
            float4 sampled = cubeTexture.Sample(input.texCoord);
            return float4(sampled.rgb * input.color, 1.0);
        }
        """;

    private readonly Camera3D camera = new();
    private readonly Perspective3D perspective = new();
    private CubeResources gpu;
    private Texture2D texture = null!;
    private float angle = 0.55f;
    private bool paused;

    /// <summary>Creates the cube mesh, procedural checker texture, Slang SPIR-V pipeline, and descriptor set.</summary>
    public override void Load()
    {
        var layer = new VkLayer(vkLayer);
        texture = CreateCheckerTexture(graphics2D);
        var vertices = BuildCubeVertices(cube);
        var indices = BuildQuadIndices(6);

        var vertexBuffer = layer.CreateBuffer((ulong)(vertices.Length * sizeof(CubeVertex)), VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.CpuToGpu);
        MemoryMarshal.AsBytes(vertices.AsSpan()).CopyTo(new Span<byte>((void*)vertexBuffer.MappedPointer, vertices.Length * sizeof(CubeVertex)));

        var indexBuffer = layer.CreateBuffer((ulong)(indices.Length * sizeof(uint)), VkBufferUsageFlags.IndexBuffer, VulkanMemoryUsage.CpuToGpu);
        MemoryMarshal.AsBytes(indices.AsSpan()).CopyTo(new Span<byte>((void*)indexBuffer.MappedPointer, indices.Length * sizeof(uint)));

        var (setLayout, pool, set, pipelineLayout, pipeline) = CreatePipeline(layer, frameContext, texture);
        gpu = new(layer, vertexBuffer, indexBuffer, (uint)indices.Length, setLayout, pool, set, pipelineLayout, pipeline);

        camera.Offset = (0f, 1.5f, 3.8f);
        camera.Rotation = (0f, -0.36f, 0f);
        screen.Title = "AlvorKit.Engine.Demo.VulkanCube";
        screen.Size = (960u, 600u);
        screen.IsVisible = true;
    }

    /// <summary>Releases cube GPU resources and logs final validation error count.</summary>
    public override void Unload()
    {
        texture.Dispose();
        gpu.Layer?.Dispose();
        log.Info($"VulkanCube exiting (validation errors: {session.ValidationErrorCount}).");
    }

    /// <summary>Advances cube rotation and processes keyboard controls.</summary>
    public override void Update(double delta)
    {
        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            screen.Close();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.Space))
            paused = !paused;

        if (!paused)
            angle += (float)(delta * 0.9);
    }

    /// <summary>Clears the swapchain and draws the 3D textured cube with Vulkan 1.3 dynamic rendering.</summary>
    public override void Render()
    {
        backbuffer.Clear((0.07f, 0.09f, 0.14f, 1.0f));

        if (!frameContext.IsFrameActive)
            return;

        camera.ComputeVectors();
        perspective.ComputeMatrix(canvas.Size, camera, ProjectionDepthRange.ZeroToOne);

        var model = Mat4.CreateRotationY(angle) * Mat4.CreateRotationX(angle * 0.6f);
        var mvp = perspective.Projection * perspective.View * model;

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

        vk.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, gpu.Pipeline);
        var set = gpu.DescriptorSet;
        vk.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, gpu.PipelineLayout, 0, 1, &set, 0, null);
        vk.CmdPushConstants(cmd, gpu.PipelineLayout, VkShaderStageFlags.Vertex, 0, (uint)sizeof(Mat4), &mvp);

        var vb = gpu.VertexBuffer.Buffer;
        ulong offset = 0;
        vk.CmdBindVertexBuffers(cmd, 0, 1, &vb, &offset);
        vk.CmdBindIndexBuffer(cmd, gpu.IndexBuffer.Buffer, 0, VkIndexType.Uint32);
        vk.CmdDrawIndexed(cmd, gpu.IndexCount, 1, 0, 0, 0);

        vk.CmdEndRendering(cmd);
        frameContext.MarkRendered();
    }

    /// <summary>Draws the shared 2D HUD panel over the Vulkan 3D scene via RootSprites and RootRoboto.</summary>
    public override void Draw()
    {
        var font = roboto[22];
        var small = roboto[16];
        sprites.Batch.Draw((18f, 18f), (520f, 118f), (0.04f, 0.05f, 0.08f, 0.82f));
        sprites.Batch.Write(font, "AlvorKit Vulkan 1.3 + Slang Cube", (32f, 28f), (0.95f, 0.97f, 1f, 1f));
        sprites.Batch.Write(
            small,
            text.Format("Canvas: {0}x{1}  Frame: {2}  Angle: {3:F2} rad", canvas.Size.X, canvas.Size.Y, metrics.Frame.Ticks, angle),
            (32f, 66f),
            (0.75f, 0.85f, 0.98f, 1f));
        sprites.Batch.Write(
            small,
            text.Format("Validation errors: {0}  [Space] Pause  [Esc] Exit", session.ValidationErrorCount),
            (32f, 94f),
            session.ValidationErrorCount == 0 ? (0.45f, 0.95f, 0.62f, 1f) : (1f, 0.4f, 0.4f, 1f));
    }

    private static Texture2D CreateCheckerTexture(IGraphics2DBackend graphics)
    {
        const uint size = 64;
        var pixels = new Vec4u8[size * size];

        for (uint y = 0; y < size; y++)
        {
            for (uint x = 0; x < size; x++)
            {
                var cell = ((x / 8) + (y / 8)) % 2 == 0;
                var border = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                pixels[y * size + x] = border
                    ? new Vec4u8(245, 248, 255, 255)
                    : cell ? new Vec4u8(230, 236, 248, 255) : new Vec4u8(130, 148, 175, 255);
            }
        }

        return new(graphics, (size, size))
        {
            PixelsMipmap = pixels,
            MinFilter = TextureFilter.LinearMipmapLinear,
            MagFilter = TextureFilter.Nearest,
            WrapS = TextureWrap.Repeat,
            WrapT = TextureWrap.Repeat,
        };
    }

    private static CubeVertex[] BuildCubeVertices(RootCube cube) =>
    [
        .. Face(cube.Front.Quad, (1.0f, 0.45f, 0.40f)),
        .. Face(cube.Back.Quad, (0.35f, 0.85f, 0.65f)),
        .. Face(cube.Top.Quad, (0.45f, 0.72f, 1.0f)),
        .. Face(cube.Bottom.Quad, (0.85f, 0.65f, 0.30f)),
        .. Face(cube.Left.Quad, (0.85f, 0.45f, 0.95f)),
        .. Face(cube.Right.Quad, (0.98f, 0.88f, 0.38f)),
    ];

    private static CubeVertex[] Face(Quad3 quad, Vec3 tint) =>
    [
        new(quad.TopLeft, tint, (0f, 0f)),
        new(quad.TopRight, tint, (1f, 0f)),
        new(quad.BottomLeft, tint, (0f, 1f)),
        new(quad.BottomRight, tint, (1f, 1f)),
    ];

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

    private static (VkDescriptorSetLayout SetLayout, VkDescriptorPool Pool, VkDescriptorSet Set, VkPipelineLayout Layout, VkPipeline Pipeline)
        CreatePipeline(VkLayer layer, VulkanFrameContext ctx, Texture2D texture)
    {
        var vertSpirv = ctx.ShaderCompiler.CompileSpirV(CubeShader, "vertexMain", ShaderStageKind.Vertex).Bytecode;
        var fragSpirv = ctx.ShaderCompiler.CompileSpirV(CubeShader, "fragmentMain", ShaderStageKind.Fragment).Bytecode;
        var vertMod = layer.CreateShaderModule(vertSpirv);
        var fragMod = layer.CreateShaderModule(fragSpirv);

        var binding = new VkDescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorType = VkDescriptorType.CombinedImageSampler,
            DescriptorCount = 1,
            StageFlags = VkShaderStageFlags.Fragment,
        };
        var setLayoutInfo = new VkDescriptorSetLayoutCreateInfo { BindingCount = 1, PBindings = &binding };
        var setLayout = layer.CreateDescriptorSetLayout(in setLayoutInfo);

        var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.CombinedImageSampler, DescriptorCount = 1 };
        var poolInfo = new VkDescriptorPoolCreateInfo { MaxSets = 1, PoolSizeCount = 1, PPoolSizes = &poolSize };
        var pool = layer.CreateDescriptorPool(in poolInfo);

        var allocInfo = new VkDescriptorSetAllocateInfo { DescriptorPool = pool, DescriptorSetCount = 1, PSetLayouts = &setLayout };
        VkDescriptorSet set = default;
        layer.Vk.AllocateDescriptorSets(layer.Device, &allocInfo, &set).EnsureSuccess("vkAllocateDescriptorSets");

        var imgInfo = new VkDescriptorImageInfo
        {
            Sampler = texture.GetVkSampler(),
            ImageView = texture.GetVkImageView(),
            ImageLayout = VkImageLayout.ShaderReadOnlyOptimal,
        };
        var write = new VkWriteDescriptorSet
        {
            DstSet = set,
            DstBinding = 0,
            DescriptorCount = 1,
            DescriptorType = VkDescriptorType.CombinedImageSampler,
            PImageInfo = &imgInfo,
        };
        layer.Vk.UpdateDescriptorSets(layer.Device, 1, &write, 0, null);

        var pushRange = new VkPushConstantRange
        {
            StageFlags = VkShaderStageFlags.Vertex,
            Offset = 0,
            Size = (uint)sizeof(Mat4),
        };
        var layoutInfo = new VkPipelineLayoutCreateInfo
        {
            SetLayoutCount = 1,
            PSetLayouts = &setLayout,
            PushConstantRangeCount = 1,
            PPushConstantRanges = &pushRange,
        };
        var pipelineLayout = layer.CreatePipelineLayout(in layoutInfo);

        ReadOnlySpan<byte> entry = "main\0"u8;

        fixed (byte* pEntry = entry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = vertMod, PName = pEntry };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = fragMod, PName = pEntry };

            var vBind = new VkVertexInputBindingDescription { Binding = 0, Stride = (uint)sizeof(CubeVertex), InputRate = VkVertexInputRate.Vertex };
            var attrs = stackalloc VkVertexInputAttributeDescription[3];
            attrs[0] = new() { Location = 0, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 0 };
            attrs[1] = new() { Location = 1, Binding = 0, Format = VkFormat.R32g32b32Sfloat, Offset = 12 };
            attrs[2] = new() { Location = 2, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 24 };

            var vInput = new VkPipelineVertexInputStateCreateInfo
            {
                VertexBindingDescriptionCount = 1,
                PVertexBindingDescriptions = &vBind,
                VertexAttributeDescriptionCount = 3,
                PVertexAttributeDescriptions = attrs,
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
                Layout = pipelineLayout,
            };

            var pipeline = layer.CreateGraphicsPipeline(in info);
            layer.Retire(vertMod);
            layer.Retire(fragMod);
            return (setLayout, pool, set, pipelineLayout, pipeline);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CubeVertex(Vec3 Position, Vec3 Color, Vec2 TexCoord);

    private readonly record struct CubeResources(
        VkLayer Layer,
        VulkanBuffer VertexBuffer,
        VulkanBuffer IndexBuffer,
        uint IndexCount,
        VkDescriptorSetLayout SetLayout,
        VkDescriptorPool Pool,
        VkDescriptorSet DescriptorSet,
        VkPipelineLayout PipelineLayout,
        VkPipeline Pipeline);
}
