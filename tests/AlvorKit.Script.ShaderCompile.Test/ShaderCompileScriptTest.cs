namespace AlvorKit;

/// <summary>Verifies spec parsing, MSBuild diagnostic formatting, and incremental caching in AlvorKit.Script.ShaderCompile.</summary>
[TestClass]
public class ShaderCompileScriptTest
{
    private const string SharedHelperSlang = """
        module SharedTint;

        public float3 ApplyTint(float3 c)
        {
            return c * float3(0.5, 0.8, 1.0);
        }
        """;

    private const string ImportingShaderSlang = """
        import SharedTint;

        struct VsOut
        {
            float4 pos : SV_Position;
            float3 color : COLOR0;
        };

        [shader("vertex")]
        VsOut vertexMain(uint id : SV_VertexID)
        {
            VsOut o;
            o.pos = float4(0.0, 0.0, 0.0, 1.0);
            o.color = float3(1.0, 1.0, 1.0);
            return o;
        }

        [shader("fragment")]
        float4 fragmentMain(VsOut input) : SV_Target
        {
            return float4(ApplyTint(input.color), 1.0);
        }
        """;

    /// <summary>Parses relative paths, explicit LogicalPath overrides, multi-target lists, and delivery modes.</summary>
    [TestMethod]
    public void SpecParser_ParsesTargetsDeliveryAndLogicalStems()
    {
        var projectDir = Path.Combine(Path.GetTempPath(), "alvor-proj");
        var internalShader = Path.Combine(projectDir, "res", "shaders", "Cube.slang");
        var externalShader = Path.Combine(Path.GetTempPath(), "shared", "SpriteBatch.slang");

        var entries = ShaderSpecParser.ParseLines(
            projectDir,
            [
                $"{internalShader}||SpirV;Metal;Wgsl|Content",
                $"{externalShader}|Shaders/SpriteBatch|SpirV|Embedded",
            ]);

        Assert.AreEqual(2, entries.Count);
        Assert.AreEqual("res/shaders/Cube", entries[0].LogicalStem);
        CollectionAssert.AreEqual(new[] { ShaderTarget.SpirV, ShaderTarget.Metal, ShaderTarget.Wgsl }, entries[0].Targets.ToArray());
        Assert.AreEqual(ShaderDeliveryMode.Content, entries[0].Delivery);

        Assert.AreEqual("Shaders/SpriteBatch", entries[1].LogicalStem);
        CollectionAssert.AreEqual(new[] { ShaderTarget.SpirV }, entries[1].Targets.ToArray());
        Assert.AreEqual(ShaderDeliveryMode.Embedded, entries[1].Delivery);
    }

    /// <summary>Rejects unknown targets and delivery modes with descriptive format errors.</summary>
    [TestMethod]
    public void SpecParser_InvalidTargetOrDelivery_ThrowsFormatException()
    {
        Assert.ThrowsExactly<FormatException>(() => ShaderSpecParser.ParseTargets("NotATarget", "Cube.slang"));
        Assert.ThrowsExactly<FormatException>(() => ShaderSpecParser.ParseTargets("", "Cube.slang"));
        Assert.ThrowsExactly<FormatException>(() => ShaderSpecParser.ParseDelivery("ZipFile", "Cube.slang"));
    }

    /// <summary>Formats Slang diagnostics into clickable MSBuild error, warning, and note lines.</summary>
    [TestMethod]
    public void DiagnosticFormatter_ConvertsSlangDiagnosticsToMsBuildFormat()
    {
        var raw = "C:\\repo\\Cube.slang(42): error 30015: undefined identifier 'foo'\n"
            + "C:\\repo\\Cube.slang(10,4): warning 41001: unused variable\n"
            + "C:\\repo\\Cube.slang(5): note: declared here";

        var formatted = ShaderDiagnosticFormatter.Format(raw, "C:\\repo\\Cube.slang", treatUnmatchedAsError: true);

        Assert.AreEqual(3, formatted.Count);
        Assert.AreEqual("C:\\repo\\Cube.slang(42,1): error SLANG30015: undefined identifier 'foo'", formatted[0]);
        Assert.AreEqual("C:\\repo\\Cube.slang(10,4): warning SLANG41001: unused variable", formatted[1]);
        Assert.AreEqual("C:\\repo\\Cube.slang(5,1): message SLANG: declared here", formatted[2]);
    }

    /// <summary>Incremental cache skips unchanged shaders, recompiles on dependency edits, and prunes stale outputs.</summary>
    [TestMethod]
    public void Runner_IncrementalCache_SkipsFreshRebuildsOnDependencyChangeAndPrunesStale()
    {
        var root = Path.Combine(Path.GetTempPath(), "alvor-shader-runner-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var shaderDir = Path.Combine(root, "res", "shaders");
            var outDir = Path.Combine(root, "obj");
            Directory.CreateDirectory(shaderDir);

            var helperPath = Path.Combine(shaderDir, "Lighting.slang");
            var cubePath = Path.Combine(shaderDir, "Cube.slang");
            File.WriteAllText(helperPath, "// v1");
            File.WriteAllText(cubePath, "// cube");

            var specFile = Path.Combine(outDir, "inputs.txt");
            var contentManifest = Path.Combine(outDir, "outputs-content.txt");
            var embeddedManifest = Path.Combine(outDir, "outputs-embedded.txt");
            var writesFile = Path.Combine(outDir, "writes.txt");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(specFile, $"{cubePath}||SpirV;Metal|Content\n");

            var compileCalls = 0;
            ShaderModuleCompileResult FakeCompile(ShaderModuleCompileRequest req)
            {
                compileCalls++;
                var artifacts = req.Targets
                    .Select(t => new ShaderCompiledArtifact(t, "", ShaderTargetInfo.FileExtension(t), [1, 2, 3, 4]))
                    .ToArray();
                return new([new("vertexMain", ShaderStageKind.Vertex)], artifacts, [cubePath, helperPath], "");
            }

            var options = new ShaderBuildOptions(root, outDir, specFile, null, contentManifest, embeddedManifest, writesFile);
            var runner = new ShaderBuildRunner(FakeCompile, TextWriter.Null, TextWriter.Null);

            var first = runner.Run(options);
            Assert.IsTrue(first.Succeeded);
            Assert.AreEqual(1, first.CompiledCount);
            Assert.AreEqual(0, first.SkippedCount);
            Assert.AreEqual(2, first.ArtifactCount);
            Assert.AreEqual(1, compileCalls);

            // Second run with no changes hits cache cleanly.
            var second = runner.Run(options);
            Assert.IsTrue(second.Succeeded);
            Assert.AreEqual(0, second.CompiledCount);
            Assert.AreEqual(1, second.SkippedCount);
            Assert.AreEqual(1, compileCalls);

            // Editing imported dependency invalidates cache and triggers recompile.
            File.WriteAllText(helperPath, "// v2 changed content length");
            var third = runner.Run(options);
            Assert.IsTrue(third.Succeeded);
            Assert.AreEqual(1, third.CompiledCount);
            Assert.AreEqual(2, compileCalls);

            // Narrowing targets from SpirV;Metal to SpirV prunes stale Cube.metal file.
            File.WriteAllText(specFile, $"{cubePath}||SpirV|Content\n");
            var fourth = runner.Run(options);
            Assert.IsTrue(fourth.Succeeded);
            Assert.AreEqual(1, fourth.ArtifactCount);
            Assert.IsTrue(File.Exists(Path.Combine(outDir, "res", "shaders", "Cube.spv")));
            Assert.IsFalse(File.Exists(Path.Combine(outDir, "res", "shaders", "Cube.metal")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>End-to-end compile writes real SPIR-V, Metal, WGSL, and DXIL artifacts plus Content and Embedded manifests.</summary>
    [TestMethod]
    public void Runner_WithRealSlangCompiler_EmitsMultiTargetContentAndEmbeddedManifests()
    {
        var root = Path.Combine(Path.GetTempPath(), "alvor-shader-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var shaderDir = Path.Combine(root, "res", "shaders");
            var outDir = Path.Combine(root, "obj");
            Directory.CreateDirectory(shaderDir);
            Directory.CreateDirectory(outDir);

            var helperPath = Path.Combine(shaderDir, "SharedTint.slang");
            var contentShaderPath = Path.Combine(shaderDir, "Cube.slang");
            var embeddedShaderPath = Path.Combine(shaderDir, "Hud.slang");
            File.WriteAllText(helperPath, SharedHelperSlang);
            File.WriteAllText(contentShaderPath, ImportingShaderSlang);
            File.WriteAllText(embeddedShaderPath, ImportingShaderSlang);

            var specFile = Path.Combine(outDir, "inputs.txt");
            var contentManifest = Path.Combine(outDir, "outputs-content.txt");
            var embeddedManifest = Path.Combine(outDir, "outputs-embedded.txt");
            var writesFile = Path.Combine(outDir, "writes.txt");

            var targets = OperatingSystem.IsWindows() ? "SpirV;Metal;Wgsl;Dxil" : "SpirV;Metal;Wgsl";
            File.WriteAllLines(
                specFile,
                [
                    $"{helperPath}||{targets}|Content",
                    $"{contentShaderPath}||{targets}|Content",
                    $"{embeddedShaderPath}|Shaders/Hud|SpirV|Embedded",
                ]);

            using var compiler = new ShaderCompiler();
            var runner = new ShaderBuildRunner(compiler.CompileModule, TextWriter.Null, TextWriter.Null);
            var options = new ShaderBuildOptions(root, outDir, specFile, null, contentManifest, embeddedManifest, writesFile);

            var summary = runner.Run(options);

            Assert.IsTrue(summary.Succeeded);
            Assert.AreEqual(3, summary.CompiledCount);
            Assert.AreEqual(1, summary.LibraryCount);

            var contentLines = File.ReadAllLines(contentManifest);
            var embeddedLines = File.ReadAllLines(embeddedManifest);
            Assert.IsTrue(contentLines.Any(static l => l.EndsWith(@"|res\shaders\Cube.spv", StringComparison.OrdinalIgnoreCase)
                || l.EndsWith("|res/shaders/Cube.spv", StringComparison.OrdinalIgnoreCase)));
            Assert.IsTrue(contentLines.Any(static l => l.Contains("Cube.metal", StringComparison.OrdinalIgnoreCase)));
            Assert.IsTrue(contentLines.Any(static l => l.Contains("Cube.wgsl", StringComparison.OrdinalIgnoreCase)));
            Assert.AreEqual(1, embeddedLines.Length);
            Assert.IsTrue(embeddedLines[0].EndsWith("|Shaders/Hud.spv", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
