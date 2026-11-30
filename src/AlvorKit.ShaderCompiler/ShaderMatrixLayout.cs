namespace AlvorKit;

/// <summary>Default matrix storage layout assumed for shader constant/push-constant buffers.</summary>
public enum ShaderMatrixLayout
{
    /// <summary>Column-major matrix layout matching <c>AlvorKit.Maths.Mat4</c>.</summary>
    ColumnMajor,

    /// <summary>Row-major matrix layout.</summary>
    RowMajor,
}
