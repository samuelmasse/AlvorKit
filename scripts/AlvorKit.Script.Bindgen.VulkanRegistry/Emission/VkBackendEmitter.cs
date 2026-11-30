namespace AlvorKit;

/// <summary>Emits the native function-pointer <c>VkBackend</c> with staged global, instance, and device proc loading.</summary>
internal class VkBackendEmitter(VkCodeEmissionContext context)
{
    /// <summary>Emits <c>VkBackend.cs</c>.</summary>
    public string Emit(VkBindingModel model)
    {
        var fields = new StringBuilder();
        var copyInstanceFields = new StringBuilder();
        var globalAssignments = new StringBuilder();
        var instanceAssignments = new StringBuilder();
        var deviceAssignments = new StringBuilder();
        var commands = new StringBuilder();

        foreach (var command in model.Commands)
        {
            var delegateType = FormatDelegateType(command);
            fields.Append(TemplateResource.Render(
                typeof(VkBackendEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/backend-field.csfrag.tmpl",
                ("DelegateType", delegateType),
                ("NativeName", command.NativeName)));

            if (command.DispatchLevel is VkDispatchLevel.Global or VkDispatchLevel.Instance)
                copyInstanceFields.AppendLine($"        {command.NativeName} = existing.{command.NativeName};");

            if (command.DispatchLevel == VkDispatchLevel.Global && command.NativeName != "vkGetInstanceProcAddr")
                globalAssignments.AppendLine($"        {command.NativeName} = ({delegateType})ResolveInstanceProc(VkInstance.Null, \"{command.NativeName}\");");
            else if (command.DispatchLevel == VkDispatchLevel.Instance)
                instanceAssignments.AppendLine($"        {command.NativeName} = ({delegateType})ResolveInstanceProc(instance, \"{command.NativeName}\");");
            else if (command.DispatchLevel == VkDispatchLevel.Device)
                deviceAssignments.AppendLine($"        {command.NativeName} = ({delegateType})ResolveDeviceProc(device, \"{command.NativeName}\");");

            var args = VkApiEmitter.FormatArguments(command);
            var call = command.ReturnType == "void"
                ? $"{command.NativeName}({args});"
                : $"return {command.NativeName}({args});";

            commands.Append(TemplateResource.Render(
                typeof(VkBackendEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/backend-command.csfrag.tmpl",
                ("ReturnType", command.ReturnType),
                ("ManagedName", command.ManagedName),
                ("Signature", VkApiEmitter.FormatSignature(command)),
                ("NativeName", command.NativeName),
                ("Call", call)));
        }

        return TemplateResource.Render(
            typeof(VkBackendEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/backend.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("ApiClass", context.Config.ApiClass),
            ("BackendClass", context.Config.BackendClass),
            ("Fields", fields.ToString()),
            ("CopyInstanceFields", copyInstanceFields.ToString()),
            ("GlobalAssignments", globalAssignments.ToString()),
            ("InstanceAssignments", instanceAssignments.ToString()),
            ("DeviceAssignments", deviceAssignments.ToString()),
            ("Commands", commands.ToString()));
    }

    private static string FormatDelegateType(VkCommandModel command) =>
        $"delegate* unmanaged[Stdcall]<{string.Join(", ", command.Parameters.Select(static p => p.ManagedType).Append(command.ReturnType))}>";
}
