namespace AlvorKit;

/// <summary>Output backend target emitted by <see cref="ShaderCompiler"/>.</summary>
public enum ShaderTarget
{
    /// <summary>Binary SPIR-V bytecode for Vulkan.</summary>
    SpirV,

    /// <summary>GLSL shader source for OpenGL.</summary>
    Glsl,

    /// <summary>DXIL bytecode for Direct3D 12.</summary>
    Dxil,

    /// <summary>Metal Shading Language source for Apple Metal.</summary>
    Metal,

    /// <summary>WebGPU Shading Language source for WebGPU.</summary>
    Wgsl,
}
