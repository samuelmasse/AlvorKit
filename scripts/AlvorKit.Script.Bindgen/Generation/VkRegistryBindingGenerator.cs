namespace AlvorKit;

/// <summary>Runs the Vulkan registry binding pipeline for one configured native library.</summary>
[ExcludeFromCodeCoverage]
internal class VkRegistryBindingGenerator
{
    private readonly NativeSourceResolver sourceResolver = new();

    /// <summary>Generates bindings from a Vulkan registry configuration.</summary>
    public async Task GenerateAsync(NativeLibraryBinding library, string? outputRoot)
    {
        await sourceResolver.EnsureSourceAsync(library);
        var config = library.Config;
        Console.WriteLine(
            $"Parsing {config.Header} (Vulkan {config.VkVersion}, " +
            $"{config.VkExtensions.Length} extensions, registry {library.Tag})");

        var model = new VkRegistryParser(config).Parse(library.HeaderPath);
        Console.WriteLine(
            $"Model: {model.Commands.Count} commands, {model.Handles.Count} handles, " +
            $"{model.Enums.Count} enums, {model.Structs.Count} structs, {model.Constants.Count} constants");

        new VkCodeEmitter(config, library.Tag).Emit(
            model,
            library.RepositoryRoot,
            outputRoot,
            library.BindingVersion);
        Console.WriteLine($"Emitted {config.ApiProject} and {config.BackendProject} ({library.BindingVersion})");
        Console.WriteLine();
    }
}
