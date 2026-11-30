namespace AlvorKit;

/// <summary>Verifies Vulkan XML registry parsing, type unification, dispatch classification, and code emission.</summary>
[TestClass]
public class VkRegistryParserTest
{
    private const string SampleVkXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <registry>
            <types>
                <type category="basetype">typedef uint32_t <name>VkFlags</name>;</type>
                <type category="basetype">typedef uint64_t <name>VkFlags64</name>;</type>
                <type category="basetype">typedef uint32_t <name>VkBool32</name>;</type>
                <type category="handle"><type>VK_DEFINE_HANDLE</type>(<name>VkInstance</name>)</type>
                <type category="handle"><type>VK_DEFINE_HANDLE</type>(<name>VkDevice</name>)</type>
                <type category="handle"><type>VK_DEFINE_HANDLE</type>(<name>VkCommandBuffer</name>)</type>
                <type category="handle"><type>VK_DEFINE_NON_DISPATCHABLE_HANDLE</type>(<name>VkBuffer</name>)</type>
                <type category="bitmask" requires="VkBufferUsageFlagBits">typedef <type>VkFlags</type> <name>VkBufferUsageFlags</name>;</type>
                <type category="bitmask" bitvalues="VkAccessFlagBits2">typedef <type>VkFlags64</type> <name>VkAccessFlags2</name>;</type>
                <type category="enum" name="VkBufferUsageFlagBits" />
                <type category="enum" name="VkAccessFlagBits2" />
                <type category="enum" name="VkResult" />
                <type category="enum" name="VkStructureType" />
                <type category="funcpointer"><proto><type>void</type> (<name>PFN_vkVoidFunction</name>)</proto>(void);</type>
                <type category="struct" name="VkBufferCreateInfo">
                    <member values="VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO"><type>VkStructureType</type> <name>sType</name></member>
                    <member>const <type>void</type>* <name>pNext</name></member>
                    <member><type>VkBufferUsageFlags</type> <name>usage</name></member>
                    <member><type>char</type> <name>label</name>[<enum>VK_MAX_NAME</enum>]</member>
                </type>
                <type category="union" name="VkClearColorValue">
                    <member><type>float</type> <name>float32</name>[4]</member>
                    <member><type>uint32_t</type> <name>uint32</name>[4]</member>
                </type>
            </types>
            <enums name="API Constants">
                <enum type="uint32_t" value="16" name="VK_MAX_NAME" />
                <enum type="uint64_t" value="(~0ULL)" name="VK_WHOLE_SIZE" />
            </enums>
            <enums name="VkResult" type="enum">
                <enum value="0" name="VK_SUCCESS" />
                <enum value="-1" name="VK_ERROR_OUT_OF_HOST_MEMORY" />
            </enums>
            <enums name="VkStructureType" type="enum">
                <enum value="12" name="VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO" />
            </enums>
            <enums name="VkBufferUsageFlagBits" type="bitmask">
                <enum bitpos="0" name="VK_BUFFER_USAGE_TRANSFER_SRC_BIT" />
                <enum bitpos="7" name="VK_BUFFER_USAGE_VERTEX_BUFFER_BIT" />
            </enums>
            <enums name="VkAccessFlagBits2" type="bitmask" bitwidth="64">
                <enum value="0" name="VK_ACCESS_2_NONE" />
                <enum bitpos="32" name="VK_ACCESS_2_SHADER_SAMPLED_READ_BIT" />
            </enums>
            <commands>
                <command>
                    <proto><type>PFN_vkVoidFunction</type> <name>vkGetInstanceProcAddr</name></proto>
                    <param><type>VkInstance</type> <name>instance</name></param>
                    <param>const <type>char</type>* <name>pName</name></param>
                </command>
                <command>
                    <proto><type>PFN_vkVoidFunction</type> <name>vkGetDeviceProcAddr</name></proto>
                    <param><type>VkDevice</type> <name>device</name></param>
                    <param>const <type>char</type>* <name>pName</name></param>
                </command>
                <command>
                    <proto><type>VkResult</type> <name>vkCreateBuffer</name></proto>
                    <param><type>VkDevice</type> <name>device</name></param>
                    <param>const <type>VkBufferCreateInfo</type>* <name>pCreateInfo</name></param>
                    <param><type>VkBuffer</type>* <name>pBuffer</name></param>
                </command>
                <command>
                    <proto><type>void</type> <name>vkCmdSetBlendConstants</name></proto>
                    <param><type>VkCommandBuffer</type> <name>commandBuffer</name></param>
                    <param>const <type>float</type> <name>blendConstants</name>[4]</param>
                </command>
                <command>
                    <proto><type>void</type> <name>vkFutureCommand14</name></proto>
                    <param><type>VkDevice</type> <name>device</name></param>
                </command>
            </commands>
            <feature api="vulkan,vulkansc" name="VK_BASE_VERSION_1_0" number="1.0">
                <require>
                    <type name="VkBufferCreateInfo" />
                    <type name="VkClearColorValue" />
                    <command name="vkGetInstanceProcAddr" />
                    <command name="vkGetDeviceProcAddr" />
                    <command name="vkCreateBuffer" />
                    <command name="vkCmdSetBlendConstants" />
                </require>
            </feature>
            <feature api="vulkan" name="VK_VERSION_1_3" number="1.3">
                <require>
                    <type name="VkAccessFlags2" />
                </require>
            </feature>
            <feature api="vulkan" name="VK_VERSION_1_4" number="1.4">
                <require>
                    <command name="vkFutureCommand14" />
                </require>
            </feature>
            <extensions>
                <extension name="VK_KHR_swapchain" number="2" supported="vulkan">
                    <require>
                        <enum value="&quot;VK_KHR_swapchain&quot;" name="VK_KHR_SWAPCHAIN_EXTENSION_NAME" />
                        <enum offset="3" extends="VkResult" name="VK_SUBOPTIMAL_KHR" />
                        <enum offset="4" dir="-" extends="VkResult" name="VK_ERROR_OUT_OF_DATE_KHR" />
                    </require>
                </extension>
            </extensions>
        </registry>
        """;

    /// <summary>Parses features up to target version, extension enum offsets, bitmasks, structs, and command dispatch levels.</summary>
    [TestMethod]
    public void Parse_ExtractsFeaturesExtensionsBitmasksAndDispatchLevels()
    {
        var config = CreateConfig();
        var model = new VkRegistryParser(config).Parse(XDocument.Parse(SampleVkXml));

        Assert.AreEqual(4, model.Commands.Count);
        Assert.IsFalse(model.Commands.Any(static c => c.NativeName == "vkFutureCommand14"));

        var getInst = model.Commands.Single(static c => c.NativeName == "vkGetInstanceProcAddr");
        var getDev = model.Commands.Single(static c => c.NativeName == "vkGetDeviceProcAddr");
        var createBuf = model.Commands.Single(static c => c.NativeName == "vkCreateBuffer");
        var blend = model.Commands.Single(static c => c.NativeName == "vkCmdSetBlendConstants");

        Assert.AreEqual(VkDispatchLevel.Global, getInst.DispatchLevel);
        Assert.AreEqual(VkDispatchLevel.Instance, getDev.DispatchLevel);
        Assert.AreEqual(VkDispatchLevel.Device, createBuf.DispatchLevel);
        Assert.AreEqual("float*", blend.Parameters[1].ManagedType);

        var vkResult = model.Enums.Single(static e => e.ManagedName == "VkResult");
        Assert.AreEqual("1000001003", vkResult.Members.Single(static m => m.ManagedName == "SuboptimalKhr").ValueExpression);
        Assert.AreEqual("-1000001004", vkResult.Members.Single(static m => m.ManagedName == "ErrorOutOfDateKhr").ValueExpression);

        var access2 = model.Enums.Single(static e => e.ManagedName == "VkAccessFlags2");
        Assert.IsTrue(access2.IsFlags);
        Assert.AreEqual("ulong", access2.UnderlyingType);
        Assert.AreEqual("0x100000000UL", access2.Members.Single(static m => m.ManagedName == "ShaderSampledRead").ValueExpression);

        var bufHandle = model.Handles.Single(static h => h.ManagedName == "VkBuffer");
        var devHandle = model.Handles.Single(static h => h.ManagedName == "VkDevice");
        Assert.IsFalse(bufHandle.IsDispatchable);
        Assert.IsTrue(devHandle.IsDispatchable);

        var createInfo = model.Structs.Single(static s => s.ManagedName == "VkBufferCreateInfo");
        Assert.AreEqual("BufferCreateInfo", createInfo.STypeMember);
        Assert.AreEqual(1, createInfo.NestedBuffers.Count);
        Assert.AreEqual(16, createInfo.NestedBuffers[0].Count);
        Assert.IsTrue(createInfo.NestedBuffers[0].IsUtf8String);

        var union = model.Structs.Single(static s => s.ManagedName == "VkClearColorValue");
        Assert.IsTrue(union.IsUnion);

        Assert.AreEqual("VK_KHR_swapchain", model.Extensions.Single().ExtensionString);
    }

    private static BindgenConfig CreateConfig() => new()
    {
        Kind = BindgenConfig.VkRegistryKind,
        Namespace = "AlvorKit",
        ApiClass = "Vk",
        ApiSummary = "Test Vulkan API.",
        BackendClass = "VkBackend",
        Prefix = "VK_",
        DigitNamePrefix = "Vk",
        VkVersion = "1.3",
        VkExtensions = ["VK_KHR_swapchain"],
        WorkDir = "vulkan-build",
        SourceDir = "Vulkan-Docs-{tag}",
        SourceTag = "v1.4.363",
        Header = "vk.xml",
        ApiProject = "out/bindgen/AlvorKit.Vulkan",
        BackendProject = "out/bindgen/AlvorKit.Vulkan.Backend",
    };
}
