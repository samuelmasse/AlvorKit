namespace AlvorKit;

/// <summary>Vulkan 1.3 + Slang renderer for <see cref="MultiApiScene"/> using <see cref="RootVk"/> directly.</summary>
internal unsafe class VulkanMultiApiRenderer(
    RootVk rootVk,
    VulkanFrameContext frameContext,
    RootBackbuffer backbuffer) : IMultiApiRenderer
{
    private const string SlangShader = """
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
            float4 accent;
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
            float3 tinted = lerp(input.color, pc.accent.rgb, 0.35);
            return float4(sampled.rgb * tinted, 1.0);
        }
        """;

    private Resources gpu;

    /// <inheritdoc />
    public void Load(RootCube cube, Texture2D texture)
    {
        var layer = new VkLayer(rootVk);
        var vertices = MultiApiScene.BuildCubeVertices(cube);
        var indices = MultiApiScene.BuildCubeIndices();

        var vb = layer.CreateBuffer((ulong)(vertices.Length * sizeof(MultiApiVertex)), VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.CpuToGpu);
        MemoryMarshal.AsBytes(vertices.AsSpan()).CopyTo(new Span<byte>((void*)vb.MappedPointer, vertices.Length * sizeof(MultiApiVertex)));

        var ib = layer.CreateBuffer((ulong)(indices.Length * sizeof(uint)), VkBufferUsageFlags.IndexBuffer, VulkanMemoryUsage.CpuToGpu);
        MemoryMarshal.AsBytes(indices.AsSpan()).CopyTo(new Span<byte>((void*)ib.MappedPointer, indices.Length * sizeof(uint)));

        var vertSpirv = frameContext.ShaderCompiler.CompileSpirV(SlangShader, "vertexMain", ShaderStageKind.Vertex).Bytecode;
        var fragSpirv = frameContext.ShaderCompiler.CompileSpirV(SlangShader, "fragmentMain", ShaderStageKind.Fragment).Bytecode;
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
            StageFlags = VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment,
            Offset = 0,
            Size = (uint)sizeof(PushData),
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

            var vBind = new VkVertexInputBindingDescription { Binding = 0, Stride = (uint)sizeof(MultiApiVertex), InputRate = VkVertexInputRate.Vertex };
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
            var colorFmt = frameContext.ColorFormat;
            var rendering = new VkPipelineRenderingCreateInfo
            {
                ColorAttachmentCount = 1,
                PColorAttachmentFormats = &colorFmt,
                DepthAttachmentFormat = frameContext.DepthFormat,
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
            gpu = new(layer, vb, ib, set, pipelineLayout, pipeline);
        }
    }

    /// <inheritdoc />
    public void Render(MultiApiScene scene, Vec2u canvasSize)
    {
        backbuffer.Clear(scene.ClearColor);

        if (!frameContext.IsFrameActive || gpu.Layer == null)
            return;

        var push = new PushData(
            scene.ComputeMvp(canvasSize, ProjectionDepthRange.ZeroToOne),
            (scene.AccentTint.X, scene.AccentTint.Y, scene.AccentTint.Z, 1f));

        var vk = rootVk.Vk;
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
        vk.CmdPushConstants(cmd, gpu.PipelineLayout, VkShaderStageFlags.Vertex | VkShaderStageFlags.Fragment, 0, (uint)sizeof(PushData), &push);

        var vb = gpu.VertexBuffer.Buffer;
        ulong offset = 0;
        vk.CmdBindVertexBuffers(cmd, 0, 1, &vb, &offset);
        vk.CmdBindIndexBuffer(cmd, gpu.IndexBuffer.Buffer, 0, VkIndexType.Uint32);
        vk.CmdDrawIndexed(cmd, 36, 1, 0, 0, 0);

        vk.CmdEndRendering(cmd);
        frameContext.MarkRendered();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        gpu.Layer?.Dispose();
        gpu = default;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PushData(Mat4 Mvp, Vec4 Accent);

    private readonly record struct Resources(
        VkLayer? Layer,
        VulkanBuffer VertexBuffer,
        VulkanBuffer IndexBuffer,
        VkDescriptorSet DescriptorSet,
        VkPipelineLayout PipelineLayout,
        VkPipeline Pipeline);
}
