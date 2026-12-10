namespace AlvorKit;

/// <summary>Verifies external Roslyn eval compilation, live DI execution, frozen eval, and single-method patch validation.</summary>
[TestClass]
public class AlvorBridgeScriptTests
{
    /// <summary>Verifies compiling a wrapped snippet with <c>--inject</c> and executing it against a live BridgeHost scope.</summary>
    [TestMethod]
    public async Task EvalCompilerExecutesWrappedSnippetWithScopeDi()
    {
        var dir = CreateTempDir();
        var root = new Injector().Scope<EvalTestRootScope>();
        var graph = new InjectorScopeGraph(root, "EvalCliApp");
        root.Add(new SampleCounter(41));
        using var host = new BridgeHost(graph, new("EvalCliApp", 0, dir));
        host.SetCompilationAssembly(typeof(AlvorBridgeScriptTests).Assembly);
        var session = host.Start();

        try
        {
            using var client = new BridgeHttpClient(session);
            var (scopeId, attrType) = await client.ResolveScopeAsync("EvalTestRootScope", CancellationToken.None);
            var refs = await client.GetAsync<BridgeReferenceManifest>("/api/references", CancellationToken.None);

            var snippet = BridgeEvalCompiler.WrapSnippet(
                "counter.Increment(); output.WriteLine(\"count=\" + counter.Value); output.Value(\"count\", counter.Value);",
                "AlvorBridgeScriptTests.SampleCounter counter",
                attrType);
            var compiled = BridgeEvalCompiler.Compile(snippet, refs);
            var result = await client.PostAsync<BridgeEvalResult>(
                $"/api/scopes/{scopeId}/eval",
                new BridgeEvalRequest(compiled.EntryType, compiled.Assembly, compiled.Symbols, false),
                CancellationToken.None);

            Assert.AreEqual("Completed", result.Status, $"{result.Error} ({result.ExceptionType})");
            Assert.AreEqual("count=42", result.Lines[0]);
            Assert.AreEqual("42", result.Values["count"]);
            Assert.AreEqual(42, root.Get<SampleCounter>().Value);

            var timeline = await client.GetRawAsync("/api/timeline", CancellationToken.None);
            Assert.IsTrue(timeline.Contains("\"category\":\"Eval\"", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies frozen eval rejects while frames beat and executes on the inspection thread once stalled.</summary>
    [TestMethod]
    public async Task FrozenEvalRunsOnlyAfterFrameHeartbeatStalls()
    {
        var dir = CreateTempDir();
        var root = new Injector().Scope<EvalTestRootScope>();
        var graph = new InjectorScopeGraph(root, "FrozenCliApp");
        root.Add(new SampleCounter(7));
        using var host = new BridgeHost(graph, new("FrozenCliApp", 0, dir));
        host.SetCompilationAssembly(typeof(AlvorBridgeScriptTests).Assembly);
        host.SetHeartbeatThreshold(TimeSpan.FromMilliseconds(40));
        var session = host.Start();

        try
        {
            using var client = new BridgeHttpClient(session);
            var (scopeId, attrType) = await client.ResolveScopeAsync("EvalTestRootScope", CancellationToken.None);
            var refs = await client.GetAsync<BridgeReferenceManifest>("/api/references", CancellationToken.None);
            var source = BridgeEvalCompiler.WrapSnippet("output.Value(\"v\", c.Value);", "AlvorBridgeScriptTests.SampleCounter c", attrType);
            var compiled = BridgeEvalCompiler.Compile(source, refs);

            host.BeatHeartbeat();
            var runningResult = await client.PostAsync<BridgeEvalResult>(
                $"/api/scopes/{scopeId}/eval",
                new BridgeEvalRequest(compiled.EntryType, compiled.Assembly, compiled.Symbols, true),
                CancellationToken.None);
            Assert.AreEqual("GameRunning", runningResult.Status);

            await Task.Delay(80);
            var frozenResult = await client.PostAsync<BridgeEvalResult>(
                $"/api/scopes/{scopeId}/eval",
                new BridgeEvalRequest(compiled.EntryType, compiled.Assembly, compiled.Symbols, true),
                CancellationToken.None);
            Assert.AreEqual("Completed", frozenResult.Status);
            Assert.AreEqual("7", frozenResult.Values["v"]);
            Assert.IsTrue(frozenResult.Frozen);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies single-method body edits pass validation while structural and unsupported edits are rejected.</summary>
    [TestMethod]
    public void PatchEditValidatorEnforcesSingleMethodBodyBoundary()
    {
        const string Original = """
            namespace Demo;
            public class Calc
            {
                public int Step(int x) { return x + 1; }
                public int Other(int x) { return x * 2; }
            }
            """;

        const string ValidEdit = """
            namespace Demo;
            public class Calc
            {
                public int Step(int x) { return x + 9; }
                public int Other(int x) { return x * 2; }
            }
            """;

        var validated = ValidatePair(Original, ValidEdit);
        Assert.AreEqual("Calc.Step", validated.DisplayName);

        const string TwoMethodEdit = """
            namespace Demo;
            public class Calc
            {
                public int Step(int x) { return x + 9; }
                public int Other(int x) { return x * 3; }
            }
            """;
        Assert.ThrowsException<InvalidOperationException>(() => ValidatePair(Original, TwoMethodEdit));

        const string LambdaEdit = """
            namespace Demo;
            public class Calc
            {
                public int Step(int x) { System.Func<int> f = () => x + 1; return f(); }
                public int Other(int x) { return x * 2; }
            }
            """;
        Assert.ThrowsException<InvalidOperationException>(() => ValidatePair(Original, LambdaEdit));

        const string AddedFieldEdit = """
            namespace Demo;
            public class Calc
            {
                private int extra;
                public int Step(int x) { return x + 9; }
                public int Other(int x) { return x * 2; }
            }
            """;
        Assert.ThrowsException<InvalidOperationException>(() => ValidatePair(Original, AddedFieldEdit));
    }

    private static BridgePatchValidatedEdit ValidatePair(string oldSource, string newSource)
    {
        var refs = new MetadataReference[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Func<>).Assembly.Location)
        };
        var oldTree = CSharpSyntaxTree.ParseText(oldSource);
        var newTree = CSharpSyntaxTree.ParseText(newSource);
        var oldComp = CSharpCompilation.Create("Old", [oldTree], refs, new(OutputKind.DynamicallyLinkedLibrary));
        var newComp = CSharpCompilation.Create("New", [newTree], refs, new(OutputKind.DynamicallyLinkedLibrary));
        return BridgePatchEditValidator.Validate(
            oldSource,
            newSource,
            oldComp.GetSemanticModel(oldTree),
            newComp.GetSemanticModel(newTree),
            CancellationToken.None);
    }

    private static string CreateTempDir()
    {
        var path = Path.Join(Path.GetTempPath(), "alvor-bridge-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Mutable DI service injected into eval test snippets.</summary>
    public class SampleCounter(int initial)
    {
        private int value = initial;

        /// <summary>Gets the current counter value.</summary>
        public int Value => value;

        /// <summary>Increments the counter by one.</summary>
        public void Increment() => value++;
    }
}

/// <summary>Test scope attribute for AlvorBridge CLI tests.</summary>
[AttributeUsage(AttributeTargets.Class)]
public class EvalTestScopeAttribute : InjectorAttribute;

/// <summary>Test root injector scope for AlvorBridge CLI tests.</summary>
[EvalTestScope]
public class EvalTestRootScope : InjectorScope<EvalTestScopeAttribute>;
