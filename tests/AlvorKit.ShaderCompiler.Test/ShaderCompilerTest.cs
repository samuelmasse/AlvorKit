namespace AlvorKit;

/// <summary>Verifies in-process Slang compilation to SPIR-V, GLSL, Metal, and WGSL plus diagnostic reporting.</summary>
[TestClass]
public class ShaderCompilerTest
{
    private const string TriangleShader = """
        struct VsOut
        {
            float4 position : SV_Position;
            float3 color : COLOR0;
        };

        [shader("vertex")]
        VsOut vertexMain(uint vertexId : SV_VertexID)
        {
            float2 positions[3] = {
                float2(0.0, 0.5),
                float2(-0.5, -0.5),
                float2(0.5, -0.5)
            };
            float3 colors[3] = {
                float3(1.0, 0.2, 0.2),
                float3(0.2, 1.0, 0.2),
                float3(0.2, 0.4, 1.0)
            };

            VsOut output;
            output.position = float4(positions[vertexId], 0.0, 1.0);
            output.color = colors[vertexId];
            return output;
        }

        [shader("fragment")]
        float4 fragmentMain(VsOut input) : SV_Target
        {
            return float4(input.color, 1.0);
        }
        """;

    /// <summary>Compiles vertex and fragment entry points from one Slang module into valid SPIR-V binaries.</summary>
    [TestMethod]
    public void CompileSpirV_ProducesValidSpirVMagicWord()
    {
        using var compiler = new ShaderCompiler();
        var vertex = compiler.CompileSpirV(TriangleShader, "vertexMain", ShaderStageKind.Vertex);
        var fragment = compiler.CompileSpirV(TriangleShader, "fragmentMain", ShaderStageKind.Fragment);

        Assert.IsTrue(vertex.Bytecode.Length > 20);
        Assert.IsTrue(fragment.Bytecode.Length > 20);
        Assert.AreEqual(0x07230203u, BitConverter.ToUInt32(vertex.Bytecode, 0));
        Assert.AreEqual(0x07230203u, BitConverter.ToUInt32(fragment.Bytecode, 0));
    }

    /// <summary>Compiles the same Slang shader to GLSL, Metal, and WGSL source targets.</summary>
    [TestMethod]
    public void Compile_MultiTarget_EmitsGlslMetalAndWgsl()
    {
        using var compiler = new ShaderCompiler();
        var glsl = compiler.Compile(TriangleShader, "fragmentMain", ShaderStageKind.Fragment, ShaderTarget.Glsl);
        var metal = compiler.Compile(TriangleShader, "fragmentMain", ShaderStageKind.Fragment, ShaderTarget.Metal);
        var wgsl = compiler.Compile(TriangleShader, "fragmentMain", ShaderStageKind.Fragment, ShaderTarget.Wgsl);

        StringAssert.Contains(glsl.GetSourceText(), "void main()");
        StringAssert.Contains(metal.GetSourceText(), "fragment");
        StringAssert.Contains(wgsl.GetSourceText(), "@fragment");
    }

    /// <summary>Syntax or type errors throw ShaderCompilationException with readable Slang diagnostics.</summary>
    [TestMethod]
    public void CompileSpirV_InvalidSource_ThrowsWithDiagnostics()
    {
        using var compiler = new ShaderCompiler();
        var broken = """
            [shader("fragment")]
            float4 fragmentMain() : SV_Target
            {
                return unknownSymbol;
            }
            """;

        var ex = Assert.ThrowsExactly<ShaderCompilationException>(() =>
            compiler.CompileSpirV(broken, "fragmentMain", ShaderStageKind.Fragment));

        StringAssert.Contains(ex.Diagnostics, "unknownSymbol");
    }
}
