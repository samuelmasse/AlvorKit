namespace AlvorKit;

/// <summary>Verifies in-process Slang compilation to SPIR-V, GLSL, DXIL, Metal, and WGSL plus file/module workflows.</summary>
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

    private const string SharedMathModule = """
        module PaletteMath;

        public float3 AccentTint(float3 baseColor)
        {
            return lerp(baseColor, float3(0.25, 0.75, 1.0), 0.35);
        }
        """;

    private const string ImportingShader = """
        import PaletteMath;

        struct VsOut
        {
            float4 position : SV_Position;
            float3 color : COLOR0;
        };

        [shader("vertex")]
        VsOut vertexMain(uint vertexId : SV_VertexID)
        {
            VsOut output;
            output.position = float4(float(vertexId), 0.0, 0.0, 1.0);
            output.color = float3(1.0, 0.5, 0.2);
            return output;
        }

        [shader("fragment")]
        float4 fragmentMain(VsOut input) : SV_Target
        {
            return float4(AccentTint(input.color), 1.0);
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

    /// <summary>Compiles a multi-entry-point Slang file with an imported module across SPIR-V, Metal, WGSL, and DXIL.</summary>
    [TestMethod]
    public void CompileModule_MultiTargetAndImports_TracksDependenciesAndEmitsAllTargets()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "alvorkit-shader-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var helperPath = Path.Combine(tempDir, "PaletteMath.slang");
            var shaderPath = Path.Combine(tempDir, "AccentQuad.slang");
            File.WriteAllText(helperPath, SharedMathModule);
            File.WriteAllText(shaderPath, ImportingShader);

            using var compiler = new ShaderCompiler();
            ShaderTarget[] targets = OperatingSystem.IsWindows()
                ? [ShaderTarget.SpirV, ShaderTarget.Metal, ShaderTarget.Wgsl, ShaderTarget.Dxil]
                : [ShaderTarget.SpirV, ShaderTarget.Metal, ShaderTarget.Wgsl];

            var result = compiler.CompileModule(new(shaderPath, targets));

            Assert.AreEqual(2, result.EntryPoints.Count);
            Assert.IsTrue(result.EntryPoints.Any(static e => e.Name == "vertexMain" && e.Stage == ShaderStageKind.Vertex));
            Assert.IsTrue(result.EntryPoints.Any(static e => e.Name == "fragmentMain" && e.Stage == ShaderStageKind.Fragment));

            Assert.IsTrue(result.DependencyFiles.Any(p => string.Equals(p, Path.GetFullPath(shaderPath), StringComparison.OrdinalIgnoreCase)));
            Assert.IsTrue(result.DependencyFiles.Any(p => string.Equals(p, Path.GetFullPath(helperPath), StringComparison.OrdinalIgnoreCase)));

            var spirv = result.Artifacts.Single(static a => a.Target == ShaderTarget.SpirV);
            Assert.AreEqual("", spirv.EntryPoint);
            Assert.AreEqual(".spv", spirv.FileExtension);
            Assert.AreEqual(0x07230203u, BitConverter.ToUInt32(spirv.Bytecode, 0));

            var metal = result.Artifacts.Single(static a => a.Target == ShaderTarget.Metal);
            Assert.AreEqual("", metal.EntryPoint);
            StringAssert.Contains(metal.GetSourceText(), "vertexMain");
            StringAssert.Contains(metal.GetSourceText(), "fragmentMain");

            var wgsl = result.Artifacts.Single(static a => a.Target == ShaderTarget.Wgsl);
            Assert.AreEqual("", wgsl.EntryPoint);
            StringAssert.Contains(wgsl.GetSourceText(), "fn vertexMain");
            StringAssert.Contains(wgsl.GetSourceText(), "fn fragmentMain");

            if (OperatingSystem.IsWindows())
            {
                var dxil = result.Artifacts.Where(static a => a.Target == ShaderTarget.Dxil).ToArray();
                Assert.AreEqual(2, dxil.Length);
                Assert.IsTrue(dxil.All(static a => a.Bytecode.Length > 32 && a.FileExtension == ".dxil"));
            }
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    /// <summary>Compiling a shared library Slang module without entry points returns empty artifacts without failing.</summary>
    [TestMethod]
    public void CompileModule_LibraryWithoutEntryPoints_ReturnsEmptyArtifacts()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "alvorkit-shader-lib-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var helperPath = Path.Combine(tempDir, "PaletteMath.slang");
            File.WriteAllText(helperPath, SharedMathModule);

            using var compiler = new ShaderCompiler();
            var result = compiler.CompileModule(new(helperPath, [ShaderTarget.SpirV]));

            Assert.AreEqual(0, result.EntryPoints.Count);
            Assert.AreEqual(0, result.Artifacts.Count);
            Assert.IsTrue(result.DependencyFiles.Any(p => string.Equals(p, Path.GetFullPath(helperPath), StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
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
