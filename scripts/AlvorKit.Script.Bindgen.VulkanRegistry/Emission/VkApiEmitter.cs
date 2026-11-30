namespace AlvorKit;

/// <summary>Emits the public <c>Vk</c> API contract, <c>VkNoop</c>, and <c>VkWrapper</c>.</summary>
internal class VkApiEmitter(VkCodeEmissionContext context)
{
    /// <summary>Emits the abstract-by-default virtual <c>Vk</c> contract class.</summary>
    public string EmitApiContract(VkBindingModel model)
    {
        var members = new StringBuilder();

        foreach (var command in model.Commands)
        {
            members.Append(TemplateResource.Render(
                typeof(VkApiEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/api-command.csfrag.tmpl",
                ("NativeName", command.NativeName),
                ("ReturnType", command.ReturnType),
                ("ManagedName", command.ManagedName),
                ("Signature", FormatSignature(command))));
        }

        return TemplateResource.Render(
            typeof(VkApiEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/api-contract.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("ApiSummary", context.Config.ApiSummary),
            ("BackendClass", context.Config.BackendClass),
            ("ApiClass", context.Config.ApiClass),
            ("Members", members.ToString()));
    }

    /// <summary>Emits the <c>VkNoop</c> test double.</summary>
    public string EmitNoop(VkBindingModel model)
    {
        var methods = new StringBuilder();

        foreach (var command in model.Commands)
        {
            var body = command.ReturnType == "void" ? " { }" : " => default;";
            methods.Append(TemplateResource.Render(
                typeof(VkApiEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/noop-method.csfrag.tmpl",
                ("ReturnType", command.ReturnType),
                ("ManagedName", command.ManagedName),
                ("Signature", FormatSignature(command)),
                ("Body", body)));
        }

        return TemplateResource.Render(
            typeof(VkApiEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/noop.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("ApiClass", context.Config.ApiClass),
            ("Methods", methods.ToString()));
    }

    /// <summary>Emits the <c>VkWrapper</c> forwarding base class.</summary>
    public string EmitWrapper(VkBindingModel model)
    {
        var methods = new StringBuilder();

        foreach (var command in model.Commands)
        {
            methods.Append(TemplateResource.Render(
                typeof(VkApiEmitter),
                "res/templates/bindgen/vulkan-registry/csharp/wrapper-method.csfrag.tmpl",
                ("ReturnType", command.ReturnType),
                ("ManagedName", command.ManagedName),
                ("Signature", FormatSignature(command)),
                ("Arguments", FormatArguments(command))));
        }

        return TemplateResource.Render(
            typeof(VkApiEmitter),
            "res/templates/bindgen/vulkan-registry/csharp/wrapper.cs.tmpl",
            ("SourceHeader", context.SourceHeader()),
            ("Namespace", context.Config.Namespace),
            ("ApiClass", context.Config.ApiClass),
            ("Methods", methods.ToString()));
    }

    internal static string FormatSignature(VkCommandModel command) =>
        string.Join(", ", command.Parameters.Select(static p => $"{p.ManagedType} {p.ManagedName}"));

    internal static string FormatArguments(VkCommandModel command) =>
        string.Join(", ", command.Parameters.Select(static p => p.ManagedName));
}
