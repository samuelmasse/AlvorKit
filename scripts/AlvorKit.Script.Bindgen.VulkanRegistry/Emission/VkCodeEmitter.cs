namespace AlvorKit;

/// <summary>Writes the generated Vulkan API and proc-loading backend projects from a parsed model.</summary>
public class VkCodeEmitter(BindgenConfig config, string tag)
{
    /// <summary>Writes generated Vulkan API and backend files into the configured or overridden output root.</summary>
    public void Emit(VkBindingModel model, string repoRoot, string? outputRoot, string version)
    {
        var context = new VkCodeEmissionContext(config, tag);
        var layout = GeneratedOutput.ResolveProjectLayout(repoRoot, outputRoot, config.ApiProject, config.BackendProject);
        var apiDirectory = layout.ApiDirectory;
        var backendDirectory = layout.BackendDirectory;
        GeneratedOutput.RecreateDirectory(apiDirectory);
        GeneratedOutput.RecreateDirectory(backendDirectory);

        var enumsDirectory = Path.Combine(apiDirectory, "Enums");
        var structsDirectory = Path.Combine(apiDirectory, "Structs");
        Directory.CreateDirectory(enumsDirectory);
        Directory.CreateDirectory(structsDirectory);

        var apiProjectName = Path.GetFileName(config.ApiProject);
        var backendProjectName = Path.GetFileName(config.BackendProject);
        var projects = new VkProjectEmitter(context);
        File.WriteAllText(Path.Combine(layout.Root, "Directory.Build.props"), GeneratedOutput.EmitSharedProps());
        File.WriteAllText(Path.Combine(apiDirectory, apiProjectName + ".csproj"), projects.EmitApiProject(version));
        File.WriteAllText(Path.Combine(backendDirectory, backendProjectName + ".csproj"), projects.EmitBackendProject(version, apiProjectName));
        File.WriteAllText(Path.Combine(apiDirectory, "THIRD-PARTY-NOTICES.txt"), projects.EmitThirdPartyNotices());

        var types = new VkTypeEmitter(context);
        File.WriteAllText(Path.Combine(apiDirectory, config.ApiClass + "BaseTypes.cs"), types.EmitBaseTypes(model));
        File.WriteAllText(Path.Combine(apiDirectory, config.ApiClass + "Handles.cs"), types.EmitHandles(model));

        foreach (var enumModel in model.Enums)
            File.WriteAllText(Path.Combine(enumsDirectory, enumModel.ManagedName + ".cs"), types.EmitEnum(enumModel));

        foreach (var structModel in model.Structs)
            File.WriteAllText(Path.Combine(structsDirectory, structModel.ManagedName + ".cs"), types.EmitStruct(structModel));

        var api = new VkApiEmitter(context);
        File.WriteAllText(Path.Combine(apiDirectory, config.ApiClass + ".cs"), api.EmitApiContract(model));
        File.WriteAllText(Path.Combine(apiDirectory, config.ApiClass + "Noop.cs"), api.EmitNoop(model));
        File.WriteAllText(Path.Combine(apiDirectory, config.ApiClass + "Wrapper.cs"), api.EmitWrapper(model));

        var backend = new VkBackendEmitter(context);
        File.WriteAllText(Path.Combine(backendDirectory, config.BackendClass + ".cs"), backend.Emit(model));
    }
}
