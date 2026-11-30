namespace AlvorKit;

/// <summary>Vulkan entry-point dispatch level used by <c>VkBackend</c> proc loading.</summary>
public enum VkDispatchLevel
{
    /// <summary>Global entry point resolved without an instance handle.</summary>
    Global,

    /// <summary>Instance-level entry point resolved through <c>vkGetInstanceProcAddr</c>.</summary>
    Instance,

    /// <summary>Device-level entry point resolved through <c>vkGetDeviceProcAddr</c>.</summary>
    Device,
}

/// <summary>Complete parsed Vulkan binding model ready for C# code emission.</summary>
public record VkBindingModel(
    IReadOnlyList<VkHandleModel> Handles,
    IReadOnlyList<VkEnumModel> Enums,
    IReadOnlyList<VkStructModel> Structs,
    IReadOnlyList<VkCommandModel> Commands,
    IReadOnlyList<VkConstantModel> Constants,
    IReadOnlyList<VkExtensionNameModel> Extensions);

/// <summary>Represents one Vulkan dispatchable or non-dispatchable opaque handle type.</summary>
public record VkHandleModel(string NativeName, string ManagedName, bool IsDispatchable);

/// <summary>Represents one generated Vulkan enum or flags bitmask.</summary>
public record VkEnumModel(
    string NativeName,
    string ManagedName,
    bool IsFlags,
    string UnderlyingType,
    IReadOnlyList<VkEnumMemberModel> Members);

/// <summary>Represents one member inside a generated Vulkan enum or flags bitmask.</summary>
public record VkEnumMemberModel(string NativeName, string ManagedName, string ValueExpression);

/// <summary>Represents one generated Vulkan struct or union record.</summary>
public record VkStructModel(
    string NativeName,
    string ManagedName,
    bool IsUnion,
    string? STypeMember,
    IReadOnlyList<VkStructFieldModel> Fields,
    IReadOnlyList<VkInlineBufferModel> NestedBuffers);

/// <summary>Represents one field inside a generated Vulkan struct or union.</summary>
public record VkStructFieldModel(string NativeName, string ManagedName, string ManagedType);

/// <summary>Represents a nested inline-array buffer type for a fixed-size C array field.</summary>
public record VkInlineBufferModel(string NativeName, string ManagedName, string ElementType, int Count, bool IsUtf8String);

/// <summary>Represents one generated Vulkan command.</summary>
public record VkCommandModel(
    string NativeName,
    string ManagedName,
    string ReturnType,
    VkDispatchLevel DispatchLevel,
    IReadOnlyList<VkParameterModel> Parameters);

/// <summary>Represents one parameter of a generated Vulkan command.</summary>
public record VkParameterModel(string NativeName, string ManagedName, string ManagedType);

/// <summary>Represents one scalar constant from Vulkan <c>API Constants</c>.</summary>
public record VkConstantModel(string NativeName, string ManagedName, string ManagedType, string ValueExpression);

/// <summary>Represents one enabled Vulkan extension name constant.</summary>
public record VkExtensionNameModel(string NativeName, string ManagedName, string ExtensionString);
