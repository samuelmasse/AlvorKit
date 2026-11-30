namespace AlvorKit;

/// <summary>One compiled output produced for a Slang module and target backend.</summary>
public record ShaderCompiledArtifact(
    ShaderTarget Target,
    string EntryPoint,
    string FileExtension,
    byte[] Bytecode)
{
    /// <summary>Decodes UTF-8 source text for text-based targets such as GLSL, Metal, or WGSL.</summary>
    public string GetSourceText() => Encoding.UTF8.GetString(Bytecode);
}
