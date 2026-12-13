namespace AlvorKit;

/// <summary>Bootstraps Vulkan 1.3 instance, validation messenger, GLFW surface, physical device, and logical device.</summary>
internal static unsafe class VulkanDeviceSetup
{
    private const string ValidationLayerName = "VK_LAYER_KHRONOS_validation";
    private static readonly Lock LogLock = new();
    private static Log? activeLog;
    private static int validationErrorCount;

    internal static int ValidationErrorCount => Volatile.Read(ref validationErrorCount);

    internal static VulkanDeviceHandles Create(Glfw glfw, GlfwWindow window, Log? log)
    {
        if (!glfw.VulkanSupported())
            throw new InvalidOperationException("GLFW reports that Vulkan is not supported on this machine.");

        lock (LogLock)
            activeLog = log;

        var vk = new VkBackend(glfw.GetInstanceProcAddress);
        var enableValidation = ShouldEnableValidation() && HasInstanceLayer(vk, ValidationLayerName);
        var enablePortability = OperatingSystem.IsMacOS() && HasInstanceExtension(vk, VkConstants.KhrPortabilityEnumerationExtensionName);

        var instance = CreateInstance(vk, glfw, enableValidation, enablePortability);
        vk.LoadInstance(instance);

        var debugMessenger = enableValidation ? CreateDebugMessenger(vk, instance) : VkDebugUtilsMessengerEXT.Null;

        var surfaceResult = (VkResult)glfw.CreateWindowSurface(instance.Handle, window, 0, out var rawSurface);
        surfaceResult.EnsureSuccess("glfwCreateWindowSurface");
        var surface = new VkSurfaceKHR(rawSurface);

        var (physicalDevice, queueFamily, deviceName) = SelectPhysicalDevice(vk, instance, surface);
        log?.Info($"Vulkan device selected: {deviceName} (validation={(enableValidation ? "on" : "off")})");

        var device = CreateLogicalDevice(vk, physicalDevice, queueFamily);
        vk.LoadDevice(device);

        VkQueue graphicsQueue = default;
        vk.GetDeviceQueue(device, queueFamily, 0, &graphicsQueue);

        return new(vk, instance, debugMessenger, surface, physicalDevice, device, graphicsQueue, queueFamily, enableValidation);
    }

    private static bool ShouldEnableValidation()
    {
        var env = Environment.GetEnvironmentVariable("ALVORKIT_VK_VALIDATION");

        if (env != null)
            return env != "0";

#if DEBUG
        return true;
#else
        return false;
#endif
    }

    private static VkInstance CreateInstance(VkBackend vk, Glfw glfw, bool enableValidation, bool enablePortability)
    {
        var extensions = new List<string>(glfw.GetRequiredInstanceExtensions());

        if (enableValidation && !extensions.Contains(VkConstants.ExtDebugUtilsExtensionName))
            extensions.Add(VkConstants.ExtDebugUtilsExtensionName);

        if (enablePortability && !extensions.Contains(VkConstants.KhrPortabilityEnumerationExtensionName))
            extensions.Add(VkConstants.KhrPortabilityEnumerationExtensionName);

        var layers = enableValidation ? new List<string> { ValidationLayerName } : [];
        var extPtrs = AllocUtf8Array(extensions);
        var layerPtrs = AllocUtf8Array(layers);
        var appName = AllocUtf8("AlvorKit");
        var engineName = AllocUtf8("AlvorKit");

        try
        {
            var appInfo = new VkApplicationInfo
            {
                PApplicationName = appName,
                ApplicationVersion = VkConstants.MakeApiVersion(0, 1, 0, 0),
                PEngineName = engineName,
                EngineVersion = VkConstants.MakeApiVersion(0, 1, 0, 0),
                ApiVersion = VkConstants.ApiVersion13,
            };

            var messengerInfo = MakeDebugMessengerCreateInfo();

            fixed (byte** pExts = extPtrs)
            fixed (byte** pLayers = layerPtrs)
            {
                var createInfo = new VkInstanceCreateInfo
                {
                    PNext = enableValidation ? &messengerInfo : null,
                    Flags = enablePortability ? VkInstanceCreateFlags.EnumeratePortabilityKhr : VkInstanceCreateFlags.None,
                    PApplicationInfo = &appInfo,
                    EnabledExtensionCount = (uint)extPtrs.Length,
                    PpEnabledExtensionNames = extPtrs.Length > 0 ? pExts : null,
                    EnabledLayerCount = (uint)layerPtrs.Length,
                    PpEnabledLayerNames = layerPtrs.Length > 0 ? pLayers : null,
                };

                VkInstance instance = default;
                vk.CreateInstance(&createInfo, null, &instance).EnsureSuccess("vkCreateInstance");
                return instance;
            }
        }
        finally
        {
            FreeUtf8(appName);
            FreeUtf8(engineName);
            FreeUtf8Array(extPtrs);
            FreeUtf8Array(layerPtrs);
        }
    }

    private static VkDebugUtilsMessengerEXT CreateDebugMessenger(VkBackend vk, VkInstance instance)
    {
        var createInfo = MakeDebugMessengerCreateInfo();
        VkDebugUtilsMessengerEXT messenger = default;
        vk.CreateDebugUtilsMessengerEXT(instance, &createInfo, null, &messenger).EnsureSuccess("vkCreateDebugUtilsMessengerEXT");
        return messenger;
    }

    private static VkDebugUtilsMessengerCreateInfoEXT MakeDebugMessengerCreateInfo()
    {
        delegate* unmanaged[Stdcall]<
            VkDebugUtilsMessageSeverityFlagsEXT,
            VkDebugUtilsMessageTypeFlagsEXT,
            VkDebugUtilsMessengerCallbackDataEXT*,
            void*,
            VkBool32> callback = &DebugCallback;

        return new()
        {
            MessageSeverity = VkDebugUtilsMessageSeverityFlagsEXT.WarningExt | VkDebugUtilsMessageSeverityFlagsEXT.ErrorExt,
            MessageType = VkDebugUtilsMessageTypeFlagsEXT.GeneralExt
                | VkDebugUtilsMessageTypeFlagsEXT.ValidationExt
                | VkDebugUtilsMessageTypeFlagsEXT.PerformanceExt,
            PfnUserCallback = (nint)callback,
        };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static VkBool32 DebugCallback(
        VkDebugUtilsMessageSeverityFlagsEXT severity,
        VkDebugUtilsMessageTypeFlagsEXT messageType,
        VkDebugUtilsMessengerCallbackDataEXT* pCallbackData,
        void* pUserData)
    {
        var message = pCallbackData != null && pCallbackData->PMessage != null
            ? Marshal.PtrToStringUTF8((nint)pCallbackData->PMessage) ?? ""
            : "";

        if ((severity & VkDebugUtilsMessageSeverityFlagsEXT.ErrorExt) != 0)
        {
            Interlocked.Increment(ref validationErrorCount);
            activeLog?.Error($"[Vulkan Validation] {message}");
        }
        else if ((severity & VkDebugUtilsMessageSeverityFlagsEXT.WarningExt) != 0)
        {
            activeLog?.Warn($"[Vulkan Validation] {message}");
        }

        return VkBool32.False;
    }

    private static (VkPhysicalDevice Device, uint QueueFamily, string Name) SelectPhysicalDevice(
        VkBackend vk,
        VkInstance instance,
        VkSurfaceKHR surface)
    {
        uint count = 0;
        vk.EnumeratePhysicalDevices(instance, &count, null).EnsureSuccess("vkEnumeratePhysicalDevices");

        if (count == 0)
            throw new InvalidOperationException("No Vulkan-compatible physical GPU was found.");

        var devices = new VkPhysicalDevice[count];

        fixed (VkPhysicalDevice* pDevices = devices)
            vk.EnumeratePhysicalDevices(instance, &count, pDevices).EnsureSuccess("vkEnumeratePhysicalDevices");

        VkPhysicalDevice bestDevice = default;
        uint bestQueue = 0;
        string bestName = "";
        var bestScore = -1;

        foreach (var candidate in devices)
        {
            VkPhysicalDeviceProperties props = default;
            vk.GetPhysicalDeviceProperties(candidate, &props);

            if (props.ApiVersion < VkConstants.ApiVersion13)
                continue;

            if (!HasDeviceExtension(vk, candidate, VkConstants.KhrSwapchainExtensionName))
                continue;

            if (!TryFindGraphicsPresentQueueFamily(vk, candidate, surface, out var queueFamily))
                continue;

            var score = props.DeviceType switch
            {
                VkPhysicalDeviceType.DiscreteGpu => 1000,
                VkPhysicalDeviceType.IntegratedGpu => 500,
                VkPhysicalDeviceType.VirtualGpu => 200,
                _ => 100,
            };

            if (score > bestScore)
            {
                bestScore = score;
                bestDevice = candidate;
                bestQueue = queueFamily;
                bestName = props.DeviceName.ToUtf8String();
            }
        }

        if (bestDevice.IsNull)
            throw new InvalidOperationException("No physical GPU supports Vulkan 1.3 with VK_KHR_swapchain and graphics presentation.");

        return (bestDevice, bestQueue, bestName);
    }

    private static VkDevice CreateLogicalDevice(VkBackend vk, VkPhysicalDevice physicalDevice, uint queueFamily)
    {
        var extensions = new List<string> { VkConstants.KhrSwapchainExtensionName };

        if (HasDeviceExtension(vk, physicalDevice, "VK_KHR_portability_subset"))
            extensions.Add("VK_KHR_portability_subset");

        var extPtrs = AllocUtf8Array(extensions);

        try
        {
            var priority = 1.0f;
            var queueInfo = new VkDeviceQueueCreateInfo
            {
                QueueFamilyIndex = queueFamily,
                QueueCount = 1,
                PQueuePriorities = &priority,
            };

            var supported = new VkPhysicalDeviceFeatures2();
            vk.GetPhysicalDeviceFeatures2(physicalDevice, &supported);

            var features11 = new VkPhysicalDeviceVulkan11Features
            {
                ShaderDrawParameters = VkBool32.True,
            };

            var features13 = new VkPhysicalDeviceVulkan13Features
            {
                PNext = &features11,
                DynamicRendering = VkBool32.True,
                Synchronization2 = VkBool32.True,
            };

            var features2 = new VkPhysicalDeviceFeatures2
            {
                PNext = &features13,
                Features = new()
                {
                    TextureCompressionBC = supported.Features.TextureCompressionBC,
                    SamplerAnisotropy = supported.Features.SamplerAnisotropy,
                    DepthClamp = supported.Features.DepthClamp,
                    IndependentBlend = supported.Features.IndependentBlend,
                    ImageCubeArray = supported.Features.ImageCubeArray,
                    MultiDrawIndirect = supported.Features.MultiDrawIndirect,
                    DrawIndirectFirstInstance = supported.Features.DrawIndirectFirstInstance,
                },
            };

            fixed (byte** pExts = extPtrs)
            {
                var createInfo = new VkDeviceCreateInfo
                {
                    PNext = &features2,
                    QueueCreateInfoCount = 1,
                    PQueueCreateInfos = &queueInfo,
                    EnabledExtensionCount = (uint)extPtrs.Length,
                    PpEnabledExtensionNames = pExts,
                };

                VkDevice device = default;
                vk.CreateDevice(physicalDevice, &createInfo, null, &device).EnsureSuccess("vkCreateDevice");
                return device;
            }
        }
        finally
        {
            FreeUtf8Array(extPtrs);
        }
    }

    private static bool TryFindGraphicsPresentQueueFamily(
        VkBackend vk,
        VkPhysicalDevice device,
        VkSurfaceKHR surface,
        out uint familyIndex)
    {
        uint count = 0;
        vk.GetPhysicalDeviceQueueFamilyProperties(device, &count, null);
        var families = new VkQueueFamilyProperties[count];

        fixed (VkQueueFamilyProperties* pFamilies = families)
            vk.GetPhysicalDeviceQueueFamilyProperties(device, &count, pFamilies);

        for (uint i = 0; i < count; i++)
        {
            if ((families[i].QueueFlags & VkQueueFlags.Graphics) == 0)
                continue;

            VkBool32 supported = default;
            vk.GetPhysicalDeviceSurfaceSupportKHR(device, i, surface, &supported).EnsureSuccess("vkGetPhysicalDeviceSurfaceSupportKHR");

            if (supported)
            {
                familyIndex = i;
                return true;
            }
        }

        familyIndex = 0;
        return false;
    }

    private static bool HasInstanceLayer(VkBackend vk, string layerName)
    {
        uint count = 0;

        if (vk.EnumerateInstanceLayerProperties(&count, null) != VkResult.Success || count == 0)
            return false;

        var layers = new VkLayerProperties[count];

        fixed (VkLayerProperties* pLayers = layers)
            vk.EnumerateInstanceLayerProperties(&count, pLayers);

        foreach (var layer in layers)
        {
            if (layer.LayerName.ToUtf8String() == layerName)
                return true;
        }

        return false;
    }

    private static bool HasInstanceExtension(VkBackend vk, string extensionName)
    {
        uint count = 0;

        if (vk.EnumerateInstanceExtensionProperties(null, &count, null) != VkResult.Success || count == 0)
            return false;

        var extensions = new VkExtensionProperties[count];

        fixed (VkExtensionProperties* pExts = extensions)
            vk.EnumerateInstanceExtensionProperties(null, &count, pExts);

        foreach (var ext in extensions)
        {
            if (ext.ExtensionName.ToUtf8String() == extensionName)
                return true;
        }

        return false;
    }

    private static bool HasDeviceExtension(VkBackend vk, VkPhysicalDevice device, string extensionName)
    {
        uint count = 0;

        if (vk.EnumerateDeviceExtensionProperties(device, null, &count, null) != VkResult.Success || count == 0)
            return false;

        var extensions = new VkExtensionProperties[count];

        fixed (VkExtensionProperties* pExts = extensions)
            vk.EnumerateDeviceExtensionProperties(device, null, &count, pExts);

        foreach (var ext in extensions)
        {
            if (ext.ExtensionName.ToUtf8String() == extensionName)
                return true;
        }

        return false;
    }

    private static byte* AllocUtf8(string value) => (byte*)Marshal.StringToCoTaskMemUTF8(value);

    private static void FreeUtf8(byte* ptr) => Marshal.FreeCoTaskMem((nint)ptr);

    private static byte*[] AllocUtf8Array(List<string> values)
    {
        var result = new byte*[values.Count];

        for (var i = 0; i < values.Count; i++)
            result[i] = AllocUtf8(values[i]);

        return result;
    }

    private static void FreeUtf8Array(byte*[] pointers)
    {
        foreach (var ptr in pointers)
            FreeUtf8(ptr);
    }
}

internal readonly record struct VulkanDeviceHandles(
    VkBackend Vk,
    VkInstance Instance,
    VkDebugUtilsMessengerEXT DebugMessenger,
    VkSurfaceKHR Surface,
    VkPhysicalDevice PhysicalDevice,
    VkDevice Device,
    VkQueue GraphicsQueue,
    uint QueueFamilyIndex,
    bool ValidationEnabled);
