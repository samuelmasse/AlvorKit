namespace AlvorKit;

/// <summary>Owns the descriptor layout, pipeline layout, and graphics pipeline for <see cref="VulkanGraphics2DBackend"/>.</summary>
internal readonly record struct VulkanSpriteBatchPipeline(
    VkDescriptorSetLayout DescriptorSetLayout,
    VkPipelineLayout Layout,
    VkPipeline Pipeline)
{
    private const string SpriteBatchShaderResource = "Shaders/SpriteBatch.spv";

    /// <summary>Builds the sprite-batch Vulkan 1.3 dynamic-rendering pipeline from embedded SPIR-V.</summary>
    internal static unsafe VulkanSpriteBatchPipeline Create(VkLayer layer, VkFormat colorFormat, int textureSlots)
    {
        var spirv = LoadEmbeddedSpirV(SpriteBatchShaderResource);
        var shaderModule = layer.CreateShaderModule(spirv);

        var binding = new VkDescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorType = VkDescriptorType.CombinedImageSampler,
            DescriptorCount = (uint)textureSlots,
            StageFlags = VkShaderStageFlags.Fragment,
        };
        var setLayoutInfo = new VkDescriptorSetLayoutCreateInfo
        {
            BindingCount = 1,
            PBindings = &binding,
        };
        var descriptorSetLayout = layer.CreateDescriptorSetLayout(in setLayoutInfo);

        var pipelineLayoutInfo = new VkPipelineLayoutCreateInfo
        {
            SetLayoutCount = 1,
            PSetLayouts = &descriptorSetLayout,
        };
        var pipelineLayout = layer.CreatePipelineLayout(in pipelineLayoutInfo);

        ReadOnlySpan<byte> vertexEntry = "vertexMain\0"u8;
        ReadOnlySpan<byte> fragmentEntry = "fragmentMain\0"u8;

        fixed (byte* pVertexEntry = vertexEntry)
        fixed (byte* pFragmentEntry = fragmentEntry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = shaderModule, PName = pVertexEntry };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = shaderModule, PName = pFragmentEntry };

            var vertexBinding = new VkVertexInputBindingDescription
            {
                Binding = 0,
                Stride = (uint)SpriteBatchVertex.Size,
                InputRate = VkVertexInputRate.Vertex,
            };
            var attrs = stackalloc VkVertexInputAttributeDescription[4];
            attrs[0] = new() { Location = 0, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 0 };
            attrs[1] = new() { Location = 1, Binding = 0, Format = VkFormat.R32g32b32a32Sfloat, Offset = 8 };
            attrs[2] = new() { Location = 2, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 24 };
            attrs[3] = new() { Location = 3, Binding = 0, Format = VkFormat.R32Sfloat, Offset = 32 };

            var vertexInput = new VkPipelineVertexInputStateCreateInfo
            {
                VertexBindingDescriptionCount = 1,
                PVertexBindingDescriptions = &vertexBinding,
                VertexAttributeDescriptionCount = 4,
                PVertexAttributeDescriptions = attrs,
            };
            var inputAssembly = new VkPipelineInputAssemblyStateCreateInfo
            {
                Topology = VkPrimitiveTopology.TriangleList,
            };
            var viewportState = new VkPipelineViewportStateCreateInfo
            {
                ViewportCount = 1,
                ScissorCount = 1,
            };
            var rasterizer = new VkPipelineRasterizationStateCreateInfo
            {
                PolygonMode = VkPolygonMode.Fill,
                CullMode = VkCullModeFlags.Back,
                FrontFace = VkFrontFace.CounterClockwise,
                LineWidth = 1f,
            };
            var multisample = new VkPipelineMultisampleStateCreateInfo
            {
                RasterizationSamples = VkSampleCountFlags.Vk1,
            };
            var colorBlendAttachment = new VkPipelineColorBlendAttachmentState
            {
                BlendEnable = VkBool32.True,
                SrcColorBlendFactor = VkBlendFactor.SrcAlpha,
                DstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = VkBlendOp.Add,
                SrcAlphaBlendFactor = VkBlendFactor.One,
                DstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
                AlphaBlendOp = VkBlendOp.Add,
                ColorWriteMask = VkColorComponentFlags.R | VkColorComponentFlags.G | VkColorComponentFlags.B | VkColorComponentFlags.A,
            };
            var colorBlend = new VkPipelineColorBlendStateCreateInfo
            {
                AttachmentCount = 1,
                PAttachments = &colorBlendAttachment,
            };
            var dynamicStates = stackalloc VkDynamicState[2];
            dynamicStates[0] = VkDynamicState.Viewport;
            dynamicStates[1] = VkDynamicState.Scissor;
            var dynamicState = new VkPipelineDynamicStateCreateInfo
            {
                DynamicStateCount = 2,
                PDynamicStates = dynamicStates,
            };

            var format = colorFormat;
            var renderingCreateInfo = new VkPipelineRenderingCreateInfo
            {
                ColorAttachmentCount = 1,
                PColorAttachmentFormats = &format,
            };

            var pipelineInfo = new VkGraphicsPipelineCreateInfo
            {
                PNext = &renderingCreateInfo,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PColorBlendState = &colorBlend,
                PDynamicState = &dynamicState,
                Layout = pipelineLayout,
            };

            var graphicsPipeline = layer.CreateGraphicsPipeline(in pipelineInfo);
            layer.Retire(shaderModule);
            return new(descriptorSetLayout, pipelineLayout, graphicsPipeline);
        }
    }

    private static byte[] LoadEmbeddedSpirV(string resourceName)
    {
        using var stream = typeof(VulkanGraphics2DBackend).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded SPIR-V shader resource '{resourceName}'.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
