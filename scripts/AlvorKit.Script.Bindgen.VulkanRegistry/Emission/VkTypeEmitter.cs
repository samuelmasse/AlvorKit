namespace AlvorKit;

/// <summary>Emits generated Vulkan handles, base types, constants, enums, and structs.</summary>
internal class VkTypeEmitter(VkCodeEmissionContext context)
{
    /// <summary>Emits <c>VkBool32</c> and <c>VkConstants</c>.</summary>
    public string EmitBaseTypes(VkBindingModel model)
    {
        var constants = new StringBuilder();

        foreach (var c in model.Constants)
        {
            constants.AppendLine();
            constants.AppendLine($"    /// <summary>Native <c>{c.NativeName}</c>.</summary>");
            constants.AppendLine($"    public const {c.ManagedType} {c.ManagedName} = {c.ValueExpression};");
        }

        var extensions = new StringBuilder();

        foreach (var ext in model.Extensions)
        {
            extensions.AppendLine();
            extensions.AppendLine($"    /// <summary>Native extension name <c>{ext.NativeName}</c>.</summary>");
            extensions.AppendLine($"    public const string {ext.ManagedName} = \"{ext.ExtensionString}\";");
        }

        return TemplateResource.Render(
            typeof(VkTypeEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/basetypes.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("ApiClass", context.Config.ApiClass),
            ("Constants", constants.ToString()),
            ("Extensions", extensions.ToString()));
    }

    /// <summary>Emits all dispatchable and non-dispatchable Vulkan handles.</summary>
    public string EmitHandles(VkBindingModel model)
    {
        var handles = new StringBuilder();

        foreach (var handle in model.Handles)
        {
            var kind = handle.IsDispatchable ? "dispatchable" : "non-dispatchable";
            var underlying = handle.IsDispatchable ? "nint" : "ulong";
            handles.Append(TemplateResource.Render(
                typeof(VkTypeEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/handle.csfrag.tmpl",
                ("Summary", $"Vulkan {kind} handle <c>{handle.NativeName}</c>."),
                ("Handle", handle.ManagedName),
                ("UnderlyingType", underlying)));
        }

        return TemplateResource.Render(
            typeof(VkTypeEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/handles.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("Handles", handles.ToString()));
    }

    /// <summary>Emits one generated Vulkan enum or flags bitmask.</summary>
    public string EmitEnum(VkEnumModel enumModel)
    {
        var members = new StringBuilder();

        foreach (var member in enumModel.Members)
        {
            members.Append(TemplateResource.Render(
                typeof(VkTypeEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/enum-member.csfrag.tmpl",
                ("NativeName", member.NativeName),
                ("ManagedName", member.ManagedName),
                ("Value", member.ValueExpression)));
        }

        var summary = enumModel.IsFlags
            ? $"Vulkan bitmask flags <c>{enumModel.ManagedName}</c>."
            : $"Vulkan enumeration <c>{enumModel.NativeName}</c>.";

        return TemplateResource.Render(
            typeof(VkTypeEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/enum.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("Summary", summary),
            ("Flags", enumModel.IsFlags ? "[Flags]" + Environment.NewLine : ""),
            ("ManagedName", enumModel.ManagedName),
            ("UnderlyingType", enumModel.UnderlyingType),
            ("Members", members.ToString()));
    }

    /// <summary>Emits one generated Vulkan struct or union.</summary>
    public string EmitStruct(VkStructModel structModel)
    {
        var fields = new StringBuilder();
        var fieldOffset = structModel.IsUnion ? "[FieldOffset(0)] " : "";

        foreach (var field in structModel.Fields)
        {
            fields.Append(TemplateResource.Render(
                typeof(VkTypeEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/struct-field.csfrag.tmpl",
                ("NativeName", field.NativeName),
                ("FieldOffset", fieldOffset),
                ("ManagedType", field.ManagedType),
                ("ManagedName", field.ManagedName)));
        }

        var constructor = structModel.STypeMember is { } sTypeMember
            ? TemplateResource.Render(
                typeof(VkTypeEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/struct-ctor.csfrag.tmpl",
                ("ManagedName", structModel.ManagedName),
                ("STypeMember", sTypeMember))
            : "";

        var nestedBuffers = new StringBuilder();

        foreach (var buffer in structModel.NestedBuffers)
        {
            var utf8Helper = buffer.IsUtf8String
                ? Environment.NewLine + Environment.NewLine +
                  "        /// <summary>Decodes this null-terminated UTF-8 byte buffer to a managed string.</summary>" + Environment.NewLine +
                  "        public string ToUtf8String()" + Environment.NewLine +
                  "        {" + Environment.NewLine +
                  "            ReadOnlySpan<byte> span = global::System.Runtime.InteropServices.MemoryMarshal" + Environment.NewLine +
                  $"                .CreateReadOnlySpan(ref element, {buffer.Count});" + Environment.NewLine +
                  "            var length = span.IndexOf((byte)0);" + Environment.NewLine +
                  "            return global::System.Text.Encoding.UTF8.GetString(length >= 0 ? span[..length] : span);" + Environment.NewLine +
                  "        }"
                : "";

            nestedBuffers.Append(TemplateResource.Render(
                typeof(VkTypeEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/inline-buffer.csfrag.tmpl",
                ("NativeName", buffer.NativeName),
                ("Count", buffer.Count.ToString(CultureInfo.InvariantCulture)),
                ("ElementType", buffer.ElementType),
                ("ManagedName", buffer.ManagedName),
                ("Utf8Helper", utf8Helper)));
        }

        var isUnsafe = structModel.Fields.Any(static f => f.ManagedType.Contains('*'));
        var layout = structModel.IsUnion ? "[StructLayout(LayoutKind.Explicit)]" : "[StructLayout(LayoutKind.Sequential)]";
        var summary = structModel.IsUnion
            ? $"Vulkan native union <c>{structModel.NativeName}</c>."
            : $"Vulkan native structure <c>{structModel.NativeName}</c>.";

        return TemplateResource.Render(
            typeof(VkTypeEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/struct.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("Summary", summary),
            ("StructLayout", layout),
            ("Unsafe", isUnsafe ? "unsafe " : ""),
            ("ManagedName", structModel.ManagedName),
            ("Fields", fields.ToString()),
            ("Constructor", constructor),
            ("NestedBuffers", nestedBuffers.ToString()));
    }
}
