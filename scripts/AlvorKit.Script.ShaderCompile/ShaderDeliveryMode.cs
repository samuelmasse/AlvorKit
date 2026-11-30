namespace AlvorKit;

/// <summary>Controls how compiled shader artifacts are delivered into the consuming project's build output.</summary>
internal enum ShaderDeliveryMode
{
    /// <summary>Copies compiled shader files to the build and publish output directories at their logical relative paths.</summary>
    Content,

    /// <summary>Packs compiled shader files into the compiled assembly as <c>EmbeddedResource</c> entries.</summary>
    Embedded,

    /// <summary>Writes compiled shader files only to the shader output directory without copying or embedding.</summary>
    None,
}
