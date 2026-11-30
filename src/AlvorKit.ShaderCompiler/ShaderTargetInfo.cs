namespace AlvorKit;

/// <summary>Maps <see cref="ShaderTarget"/> values to names, file extensions, and multi-entry-point behavior.</summary>
public static class ShaderTargetInfo
{
    /// <summary>Parses a target name such as <c>SpirV</c>, <c>Metal</c>, <c>Wgsl</c>, <c>Dxil</c>, or <c>Glsl</c>.</summary>
    public static bool TryParse(string value, out ShaderTarget target)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "spirv":
            case "spv":
                target = ShaderTarget.SpirV;
                return true;
            case "glsl":
                target = ShaderTarget.Glsl;
                return true;
            case "dxil":
                target = ShaderTarget.Dxil;
                return true;
            case "metal":
            case "msl":
                target = ShaderTarget.Metal;
                return true;
            case "wgsl":
                target = ShaderTarget.Wgsl;
                return true;
            default:
                target = default;
                return false;
        }
    }

    /// <summary>Returns the canonical file extension (including leading dot) for <paramref name="target"/>.</summary>
    public static string FileExtension(ShaderTarget target) => target switch
    {
        ShaderTarget.SpirV => ".spv",
        ShaderTarget.Glsl => ".glsl",
        ShaderTarget.Dxil => ".dxil",
        ShaderTarget.Metal => ".metal",
        ShaderTarget.Wgsl => ".wgsl",
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };

    /// <summary>Returns whether <paramref name="target"/> packs multiple entry points into a single output file.</summary>
    public static bool IsMultiEntryPoint(ShaderTarget target) => target switch
    {
        ShaderTarget.SpirV => true,
        ShaderTarget.Metal => true,
        ShaderTarget.Wgsl => true,
        ShaderTarget.Dxil => false,
        ShaderTarget.Glsl => false,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };
}
