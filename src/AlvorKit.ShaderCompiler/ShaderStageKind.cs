namespace AlvorKit;

/// <summary>Programmable GPU pipeline stage for a shader entry point.</summary>
public enum ShaderStageKind
{
    /// <summary>Vertex shader stage.</summary>
    Vertex,

    /// <summary>Fragment (pixel) shader stage.</summary>
    Fragment,

    /// <summary>Compute shader stage.</summary>
    Compute,

    /// <summary>Geometry shader stage.</summary>
    Geometry,

    /// <summary>Tessellation control (hull) shader stage.</summary>
    TessellationControl,

    /// <summary>Tessellation evaluation (domain) shader stage.</summary>
    TessellationEvaluation,
}
