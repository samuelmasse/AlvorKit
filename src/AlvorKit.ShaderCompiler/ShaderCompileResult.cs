namespace AlvorKit;

/// <summary>Compiled shader artifact and any non-fatal compiler diagnostics.</summary>
public record ShaderCompileResult(byte[] Bytecode, string Diagnostics)
{
    /// <summary>Decodes text target output (GLSL, MSL, WGSL) as UTF-8.</summary>
    public string GetSourceText() => Encoding.UTF8.GetString(Bytecode);
}
