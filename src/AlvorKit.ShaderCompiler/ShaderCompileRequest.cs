namespace AlvorKit;

/// <summary>Describes one Slang shader compilation request for a single entry point and output target.</summary>
public record ShaderCompileRequest(
    string Source,
    string EntryPoint,
    ShaderStageKind Stage,
    ShaderTarget Target,
    string ModuleName,
    string Profile,
    ShaderMatrixLayout MatrixLayout)
{
    /// <summary>Creates a request with default module name, target profile, and column-major matrix layout.</summary>
    public ShaderCompileRequest(string source, string entryPoint, ShaderStageKind stage, ShaderTarget target)
        : this(source, entryPoint, stage, target, "shader", "", ShaderMatrixLayout.ColumnMajor) { }
}
