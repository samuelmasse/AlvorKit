namespace AlvorKit;

/// <summary>Emits generated Vulkan API and backend project files.</summary>
internal class VkProjectEmitter(VkCodeEmissionContext context)
{
    /// <summary>Emits the generated public Vulkan API project file.</summary>
    public string EmitApiProject(string version) =>
        TemplateResource.Render(
            typeof(VkProjectEmitter),
            "res/templates/bindgen/vulkan-registry/api-project.csproj.tmpl",
            ("XmlBanner", context.XmlBanner()),
            ("Version", version));

    /// <summary>Emits the generated Vulkan backend project file referencing the API project.</summary>
    public string EmitBackendProject(string version, string apiProjectName) =>
        TemplateResource.Render(
            typeof(VkProjectEmitter),
            "res/templates/bindgen/vulkan-registry/backend-project.csproj.tmpl",
            ("XmlBanner", context.XmlBanner()),
            ("Version", version),
            ("ApiProjectName", apiProjectName));

    /// <summary>Emits the Khronos Vulkan registry third-party license notice.</summary>
    public string EmitThirdPartyNotices() =>
        TemplateResource.Render(
            typeof(VkProjectEmitter),
            "res/templates/bindgen/vulkan-registry/third-party-notices.txt.tmpl",
            ("Namespace", context.Config.Namespace),
            ("SourceTag", context.Tag));
}
