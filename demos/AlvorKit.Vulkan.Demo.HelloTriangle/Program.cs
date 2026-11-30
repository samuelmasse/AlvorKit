namespace AlvorKit;

/// <summary>Minimal raw GLFW + Vulkan 1.3 dynamic-rendering triangle demo using Slang shaders.</summary>
internal static unsafe class Program
{
    private const string TriangleShader = """
        struct VsOut
        {
            float4 position : SV_Position;
            float3 color : COLOR0;
        };

        [shader("vertex")]
        VsOut vertexMain(uint vertexId : SV_VertexID)
        {
            float2 positions[3] = {
                float2(0.0, 0.6),
                float2(-0.6, -0.5),
                float2(0.6, -0.5)
            };
            float3 colors[3] = {
                float3(1.0, 0.25, 0.25),
                float3(0.25, 1.0, 0.35),
                float3(0.25, 0.55, 1.0)
            };

            VsOut output;
            output.position = float4(positions[vertexId], 0.0, 1.0);
            output.color = colors[vertexId];
            return output;
        }

        [shader("fragment")]
        float4 fragmentMain(VsOut input) : SV_Target
        {
            return float4(input.color, 1.0);
        }
        """;

    private static void Main()
    {
        using var logging = new LogRuntime();
        logging.Start();
        var log = logging.Log;
        var glfw = new GlfwBackend();

        if (OperatingSystem.IsMacOS())
            glfw.InitVulkanLoader(VkBackend.LoadGetInstanceProcAddr());

        if (!glfw.Init())
            throw new InvalidOperationException("Failed to initialize GLFW.");

        try
        {
            if (!glfw.VulkanSupported())
                throw new InvalidOperationException("Vulkan is not supported on this machine.");

            glfw.WindowHint(GlfwWindowHint.ClientApi, GlfwClientApi.NoApi);
            glfw.WindowHint(GlfwWindowHint.Resizable, false);
            var window = glfw.CreateWindow(800, 600, "AlvorKit Vulkan 1.3 Hello Triangle", default, default);

            if (window == default)
                throw new InvalidOperationException("Failed to create GLFW window.");

            try
            {
                RunVulkan(glfw, window, log);
            }
            finally
            {
                glfw.DestroyWindow(window);
            }
        }
        finally
        {
            glfw.Terminate();
        }
    }

    private static void RunVulkan(Glfw glfw, GlfwWindow window, Log log)
    {
        var vk = new VkBackend(glfw.GetInstanceProcAddress);
        var instance = CreateInstance(vk, glfw);
        vk.LoadInstance(instance);

        if ((VkResult)glfw.CreateWindowSurface(instance.Handle, window, 0, out var rawSurface) != VkResult.Success)
            throw new InvalidOperationException("Failed to create Vulkan surface.");

        var surface = new VkSurfaceKHR(rawSurface);
        var (physicalDevice, queueFamily) = PickPhysicalDevice(vk, instance, surface);
        var device = CreateDevice(vk, physicalDevice, queueFamily);
        vk.LoadDevice(device);

        VkQueue queue = default;
        vk.GetDeviceQueue(device, queueFamily, 0, &queue);

        glfw.GetFramebufferSize(window, out var fbW, out var fbH);
        var (swapchain, format, extent, images, views) = CreateSwapchain(vk, physicalDevice, device, surface, (uint)fbW, (uint)fbH);
        var (pipelineLayout, pipeline) = CreatePipeline(vk, device, format);

        var poolInfo = new VkCommandPoolCreateInfo
        {
            QueueFamilyIndex = queueFamily,
            Flags = VkCommandPoolCreateFlags.ResetCommandBuffer,
        };
        VkCommandPool cmdPool = default;
        Check(vk.CreateCommandPool(device, &poolInfo, null, &cmdPool), "vkCreateCommandPool");

        var cmdAlloc = new VkCommandBufferAllocateInfo
        {
            CommandPool = cmdPool,
            Level = VkCommandBufferLevel.Primary,
            CommandBufferCount = 1,
        };
        VkCommandBuffer cmd = default;
        Check(vk.AllocateCommandBuffers(device, &cmdAlloc, &cmd), "vkAllocateCommandBuffers");

        var semInfo = new VkSemaphoreCreateInfo();
        VkSemaphore imageAvailable = default;
        VkSemaphore renderFinished = default;
        Check(vk.CreateSemaphore(device, &semInfo, null, &imageAvailable), "vkCreateSemaphore");
        Check(vk.CreateSemaphore(device, &semInfo, null, &renderFinished), "vkCreateSemaphore");

        var fenceInfo = new VkFenceCreateInfo { Flags = VkFenceCreateFlags.Signaled };
        VkFence inFlight = default;
        Check(vk.CreateFence(device, &fenceInfo, null, &inFlight), "vkCreateFence");

        log.Info("Vulkan HelloTriangle running. Press Escape or close the window to exit.");

        while (!glfw.WindowShouldClose(window))
        {
            glfw.PollEvents();

            if (glfw.GetKey(window, GlfwKey.Escape) == GlfwInputAction.Press)
                glfw.SetWindowShouldClose(window, true);

            Check(vk.WaitForFences(device, 1, &inFlight, VkBool32.True, ulong.MaxValue), "vkWaitForFences");
            Check(vk.ResetFences(device, 1, &inFlight), "vkResetFences");

            uint imageIndex = 0;
            var acq = vk.AcquireNextImageKHR(device, swapchain, ulong.MaxValue, imageAvailable, VkFence.Null, &imageIndex);

            if (acq is not (VkResult.Success or VkResult.SuboptimalKhr))
                break;

            Check(vk.ResetCommandBuffer(cmd, VkCommandBufferResetFlags.None), "vkResetCommandBuffer");
            var beginInfo = new VkCommandBufferBeginInfo { Flags = VkCommandBufferUsageFlags.OneTimeSubmit };
            Check(vk.BeginCommandBuffer(cmd, &beginInfo), "vkBeginCommandBuffer");

            Transition(vk, cmd, images[imageIndex], VkImageLayout.Undefined, VkImageLayout.ColorAttachmentOptimal);

            var clearColor = new VkClearValue();
            clearColor.Color.Float32[0] = 0.08f;
            clearColor.Color.Float32[1] = 0.10f;
            clearColor.Color.Float32[2] = 0.16f;
            clearColor.Color.Float32[3] = 1.0f;

            var colorAttachment = new VkRenderingAttachmentInfo
            {
                ImageView = views[imageIndex],
                ImageLayout = VkImageLayout.ColorAttachmentOptimal,
                LoadOp = VkAttachmentLoadOp.Clear,
                StoreOp = VkAttachmentStoreOp.Store,
                ClearValue = clearColor,
            };
            var renderInfo = new VkRenderingInfo
            {
                RenderArea = new() { Offset = default, Extent = extent },
                LayerCount = 1,
                ColorAttachmentCount = 1,
                PColorAttachments = &colorAttachment,
            };
            vk.CmdBeginRendering(cmd, &renderInfo);

            var viewport = new VkViewport
            {
                X = 0,
                Y = extent.Height,
                Width = extent.Width,
                Height = -(float)extent.Height,
                MinDepth = 0,
                MaxDepth = 1,
            };
            var scissor = new VkRect2D { Offset = default, Extent = extent };
            vk.CmdSetViewport(cmd, 0, 1, &viewport);
            vk.CmdSetScissor(cmd, 0, 1, &scissor);
            vk.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, pipeline);
            vk.CmdDraw(cmd, 3, 1, 0, 0);
            vk.CmdEndRendering(cmd);

            Transition(vk, cmd, images[imageIndex], VkImageLayout.ColorAttachmentOptimal, VkImageLayout.PresentSrcKhr);
            Check(vk.EndCommandBuffer(cmd), "vkEndCommandBuffer");

            var waitSem = new VkSemaphoreSubmitInfo { Semaphore = imageAvailable, StageMask = VkPipelineStageFlags2.ColorAttachmentOutput };
            var cmdSub = new VkCommandBufferSubmitInfo { CommandBuffer = cmd };
            var sigSem = new VkSemaphoreSubmitInfo { Semaphore = renderFinished, StageMask = VkPipelineStageFlags2.AllGraphics };
            var submit = new VkSubmitInfo2
            {
                WaitSemaphoreInfoCount = 1,
                PWaitSemaphoreInfos = &waitSem,
                CommandBufferInfoCount = 1,
                PCommandBufferInfos = &cmdSub,
                SignalSemaphoreInfoCount = 1,
                PSignalSemaphoreInfos = &sigSem,
            };
            Check(vk.QueueSubmit2(queue, 1, &submit, inFlight), "vkQueueSubmit2");

            var present = new VkPresentInfoKHR
            {
                WaitSemaphoreCount = 1,
                PWaitSemaphores = &renderFinished,
                SwapchainCount = 1,
                PSwapchains = &swapchain,
                PImageIndices = &imageIndex,
            };
            vk.QueuePresentKHR(queue, &present);
        }

        vk.DeviceWaitIdle(device);
        vk.DestroyFence(device, inFlight, null);
        vk.DestroySemaphore(device, renderFinished, null);
        vk.DestroySemaphore(device, imageAvailable, null);
        vk.DestroyCommandPool(device, cmdPool, null);
        vk.DestroyPipeline(device, pipeline, null);
        vk.DestroyPipelineLayout(device, pipelineLayout, null);

        foreach (var v in views)
            vk.DestroyImageView(device, v, null);

        vk.DestroySwapchainKHR(device, swapchain, null);
        vk.DestroyDevice(device, null);
        vk.DestroySurfaceKHR(instance, surface, null);
        vk.DestroyInstance(instance, null);
    }

    private static VkInstance CreateInstance(VkBackend vk, Glfw glfw)
    {
        var exts = glfw.GetRequiredInstanceExtensions();
        var ptrs = new byte*[exts.Length];

        for (var i = 0; i < exts.Length; i++)
            ptrs[i] = (byte*)Marshal.StringToCoTaskMemUTF8(exts[i]);

        try
        {
            var appInfo = new VkApplicationInfo { ApiVersion = VkConstants.ApiVersion13 };

            fixed (byte** pExts = ptrs)
            {
                var info = new VkInstanceCreateInfo
                {
                    PApplicationInfo = &appInfo,
                    EnabledExtensionCount = (uint)ptrs.Length,
                    PpEnabledExtensionNames = pExts,
                };
                VkInstance inst = default;
                Check(vk.CreateInstance(&info, null, &inst), "vkCreateInstance");
                return inst;
            }
        }
        finally
        {
            foreach (var p in ptrs)
                Marshal.FreeCoTaskMem((nint)p);
        }
    }

    private static (VkPhysicalDevice Device, uint QueueFamily) PickPhysicalDevice(VkBackend vk, VkInstance instance, VkSurfaceKHR surface)
    {
        uint count = 0;
        Check(vk.EnumeratePhysicalDevices(instance, &count, null), "vkEnumeratePhysicalDevices");
        var list = new VkPhysicalDevice[count];

        fixed (VkPhysicalDevice* ptr = list)
            Check(vk.EnumeratePhysicalDevices(instance, &count, ptr), "vkEnumeratePhysicalDevices");

        foreach (var dev in list)
        {
            uint qCount = 0;
            vk.GetPhysicalDeviceQueueFamilyProperties(dev, &qCount, null);
            var qProps = new VkQueueFamilyProperties[qCount];

            fixed (VkQueueFamilyProperties* pProps = qProps)
                vk.GetPhysicalDeviceQueueFamilyProperties(dev, &qCount, pProps);

            for (uint i = 0; i < qCount; i++)
            {
                if ((qProps[i].QueueFlags & VkQueueFlags.Graphics) == 0)
                    continue;

                VkBool32 supported = default;
                vk.GetPhysicalDeviceSurfaceSupportKHR(dev, i, surface, &supported);

                if (supported)
                    return (dev, i);
            }
        }

        throw new InvalidOperationException("No Vulkan graphics+present device found.");
    }

    private static VkDevice CreateDevice(VkBackend vk, VkPhysicalDevice physicalDevice, uint queueFamily)
    {
        var ext = (byte*)Marshal.StringToCoTaskMemUTF8(VkConstants.KhrSwapchainExtensionName);

        try
        {
            var priority = 1f;
            var qInfo = new VkDeviceQueueCreateInfo { QueueFamilyIndex = queueFamily, QueueCount = 1, PQueuePriorities = &priority };
            var f13 = new VkPhysicalDeviceVulkan13Features { DynamicRendering = VkBool32.True, Synchronization2 = VkBool32.True };
            var f2 = new VkPhysicalDeviceFeatures2 { PNext = &f13 };
            var extPtr = ext;
            var dInfo = new VkDeviceCreateInfo
            {
                PNext = &f2,
                QueueCreateInfoCount = 1,
                PQueueCreateInfos = &qInfo,
                EnabledExtensionCount = 1,
                PpEnabledExtensionNames = &extPtr,
            };
            VkDevice device = default;
            Check(vk.CreateDevice(physicalDevice, &dInfo, null, &device), "vkCreateDevice");
            return device;
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)ext);
        }
    }

    private static (VkSwapchainKHR Swapchain, VkFormat Format, VkExtent2D Extent, VkImage[] Images, VkImageView[] Views) CreateSwapchain(
        VkBackend vk,
        VkPhysicalDevice physicalDevice,
        VkDevice device,
        VkSurfaceKHR surface,
        uint width,
        uint height)
    {
        VkSurfaceCapabilitiesKHR caps = default;
        Check(vk.GetPhysicalDeviceSurfaceCapabilitiesKHR(physicalDevice, surface, &caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
        uint fCount = 0;
        Check(vk.GetPhysicalDeviceSurfaceFormatsKHR(physicalDevice, surface, &fCount, null), "vkGetPhysicalDeviceSurfaceFormatsKHR");
        var formats = new VkSurfaceFormatKHR[fCount];

        fixed (VkSurfaceFormatKHR* pFormats = formats)
            Check(vk.GetPhysicalDeviceSurfaceFormatsKHR(physicalDevice, surface, &fCount, pFormats), "vkGetPhysicalDeviceSurfaceFormatsKHR");

        var fmt = formats.FirstOrDefault(static f => f.Format == VkFormat.B8g8r8a8Unorm, formats[0]);
        var extent = caps.CurrentExtent.Width != uint.MaxValue ? caps.CurrentExtent : new VkExtent2D { Width = width, Height = height };
        var create = new VkSwapchainCreateInfoKHR
        {
            Surface = surface,
            MinImageCount = Math.Min(caps.MinImageCount + 1, caps.MaxImageCount > 0 ? caps.MaxImageCount : caps.MinImageCount + 1),
            ImageFormat = fmt.Format,
            ImageColorSpace = fmt.ColorSpace,
            ImageExtent = extent,
            ImageArrayLayers = 1,
            ImageUsage = VkImageUsageFlags.ColorAttachment,
            ImageSharingMode = VkSharingMode.Exclusive,
            PreTransform = caps.CurrentTransform,
            CompositeAlpha = VkCompositeAlphaFlagsKHR.OpaqueKhr,
            PresentMode = VkPresentModeKHR.FifoKhr,
            Clipped = VkBool32.True,
        };
        VkSwapchainKHR swapchain = default;
        Check(vk.CreateSwapchainKHR(device, &create, null, &swapchain), "vkCreateSwapchainKHR");

        uint imgCount = 0;
        Check(vk.GetSwapchainImagesKHR(device, swapchain, &imgCount, null), "vkGetSwapchainImagesKHR");
        var images = new VkImage[imgCount];

        fixed (VkImage* pImgs = images)
            Check(vk.GetSwapchainImagesKHR(device, swapchain, &imgCount, pImgs), "vkGetSwapchainImagesKHR");

        var views = new VkImageView[imgCount];

        for (var i = 0; i < imgCount; i++)
        {
            var viewInfo = new VkImageViewCreateInfo
            {
                Image = images[i],
                ViewType = VkImageViewType.Vk2d,
                Format = fmt.Format,
                SubresourceRange = new() { AspectMask = VkImageAspectFlags.Color, LevelCount = 1, LayerCount = 1 },
            };
            VkImageView view = default;
            Check(vk.CreateImageView(device, &viewInfo, null, &view), "vkCreateImageView");
            views[i] = view;
        }

        return (swapchain, fmt.Format, extent, images, views);
    }

    private static (VkPipelineLayout Layout, VkPipeline Pipeline) CreatePipeline(VkBackend vk, VkDevice device, VkFormat format)
    {
        using var compiler = new ShaderCompiler();
        var vert = CreateShaderModule(vk, device, compiler.CompileSpirV(TriangleShader, "vertexMain", ShaderStageKind.Vertex).Bytecode);
        var frag = CreateShaderModule(vk, device, compiler.CompileSpirV(TriangleShader, "fragmentMain", ShaderStageKind.Fragment).Bytecode);

        var layoutInfo = new VkPipelineLayoutCreateInfo();
        VkPipelineLayout layout = default;
        Check(vk.CreatePipelineLayout(device, &layoutInfo, null, &layout), "vkCreatePipelineLayout");

        ReadOnlySpan<byte> mainName = "main\0"u8;

        fixed (byte* pMain = mainName)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = vert, PName = pMain };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = frag, PName = pMain };

            var vertexInput = new VkPipelineVertexInputStateCreateInfo();
            var inputAssembly = new VkPipelineInputAssemblyStateCreateInfo { Topology = VkPrimitiveTopology.TriangleList };
            var viewportState = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
            var rasterizer = new VkPipelineRasterizationStateCreateInfo
            {
                PolygonMode = VkPolygonMode.Fill,
                CullMode = VkCullModeFlags.None,
                FrontFace = VkFrontFace.CounterClockwise,
                LineWidth = 1f,
            };
            var multisample = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = VkSampleCountFlags.Vk1 };
            var blendAttachment = new VkPipelineColorBlendAttachmentState
            {
                ColorWriteMask = VkColorComponentFlags.R | VkColorComponentFlags.G | VkColorComponentFlags.B | VkColorComponentFlags.A,
            };
            var colorBlend = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, PAttachments = &blendAttachment };
            var dynStates = stackalloc VkDynamicState[2];
            dynStates[0] = VkDynamicState.Viewport;
            dynStates[1] = VkDynamicState.Scissor;
            var dynamicState = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, PDynamicStates = dynStates };
            var rendering = new VkPipelineRenderingCreateInfo { ColorAttachmentCount = 1, PColorAttachmentFormats = &format };
            var pipelineInfo = new VkGraphicsPipelineCreateInfo
            {
                PNext = &rendering,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PColorBlendState = &colorBlend,
                PDynamicState = &dynamicState,
                Layout = layout,
            };

            VkPipeline pipeline = default;
            Check(vk.CreateGraphicsPipelines(device, VkPipelineCache.Null, 1, &pipelineInfo, null, &pipeline), "vkCreateGraphicsPipelines");
            vk.DestroyShaderModule(device, vert, null);
            vk.DestroyShaderModule(device, frag, null);
            return (layout, pipeline);
        }
    }

    private static VkShaderModule CreateShaderModule(VkBackend vk, VkDevice device, byte[] spirv)
    {
        fixed (byte* ptr = spirv)
        {
            var info = new VkShaderModuleCreateInfo { CodeSize = (nuint)spirv.Length, PCode = (uint*)ptr };
            VkShaderModule module = default;
            Check(vk.CreateShaderModule(device, &info, null, &module), "vkCreateShaderModule");
            return module;
        }
    }

    private static void Transition(VkBackend vk, VkCommandBuffer cmd, VkImage image, VkImageLayout oldLayout, VkImageLayout newLayout)
    {
        var barrier = new VkImageMemoryBarrier2
        {
            SrcStageMask = VkPipelineStageFlags2.AllCommands,
            SrcAccessMask = VkAccessFlags2.MemoryWrite,
            DstStageMask = VkPipelineStageFlags2.AllCommands,
            DstAccessMask = VkAccessFlags2.MemoryRead | VkAccessFlags2.MemoryWrite,
            OldLayout = oldLayout,
            NewLayout = newLayout,
            SrcQueueFamilyIndex = VkConstants.QueueFamilyIgnored,
            DstQueueFamilyIndex = VkConstants.QueueFamilyIgnored,
            Image = image,
            SubresourceRange = new() { AspectMask = VkImageAspectFlags.Color, LevelCount = 1, LayerCount = 1 },
        };
        var dep = new VkDependencyInfo { ImageMemoryBarrierCount = 1, PImageMemoryBarriers = &barrier };
        vk.CmdPipelineBarrier2(cmd, &dep);
    }

    private static void Check(VkResult result, string op)
    {
        if (result != VkResult.Success)
            throw new InvalidOperationException($"{op} failed with {result}.");
    }
}
