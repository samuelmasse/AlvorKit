namespace AlvorKit;

/// <summary>Describes a file-based Slang module compilation across one or more target backends.</summary>
public record ShaderModuleCompileRequest(
    string SourcePath,
    IReadOnlyList<ShaderTarget> Targets,
    IReadOnlyList<string> SearchPaths,
    ShaderMatrixLayout MatrixLayout)
{
    /// <summary>Creates a module compile request with default column-major layout and no extra search paths.</summary>
    public ShaderModuleCompileRequest(string sourcePath, IReadOnlyList<ShaderTarget> targets)
        : this(sourcePath, targets, [], ShaderMatrixLayout.ColumnMajor) { }
}
