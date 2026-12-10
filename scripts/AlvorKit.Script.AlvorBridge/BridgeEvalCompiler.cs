namespace AlvorKit;

/// <summary>Compiled eval PE assembly, portable PDB symbols, and resolved <see cref="IBridgeEvalCommand"/> entry type name.</summary>
/// <param name="Assembly">Compiled managed assembly bytes.</param>
/// <param name="Symbols">Compiled portable PDB bytes.</param>
/// <param name="EntryType">Metadata full name of the concrete <see cref="IBridgeEvalCommand"/> class.</param>
internal record BridgeCompiledEval(byte[] Assembly, byte[] Symbols, string EntryType);

/// <summary>Compiles full <see cref="IBridgeEvalCommand"/> files or C# snippets against a Bridge session's references.</summary>
internal static class BridgeEvalCompiler
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    /// <summary>Wraps a C# snippet, DI parameters, and target scope attribute into an <see cref="IBridgeEvalCommand"/>.</summary>
    internal static string WrapSnippet(string body, string? injectParameters, string? scopeAttributeType)
    {
        var ctor = string.IsNullOrWhiteSpace(injectParameters) ? "" : $"({injectParameters.Trim()})";
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(scopeAttributeType))
            sb.AppendLine($"[global::{scopeAttributeType.Replace('+', '.')}]");

        sb.AppendLine("public class BridgeEvalSnippet" + ctor + " : global::AlvorKit.IBridgeEvalCommand");
        sb.AppendLine("{");
        sb.AppendLine("    public void Run(global::AlvorKit.BridgeEvalContext output)");
        sb.AppendLine("    {");
        sb.AppendLine(body);
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>Compiles <paramref name="source"/> against <paramref name="manifest"/> into PE and portable PDB bytes.</summary>
    internal static BridgeCompiledEval Compile(string source, BridgeReferenceManifest manifest)
    {
        var sourceTree = CSharpSyntaxTree.ParseText(SourceText.From(source, Encoding.UTF8), ParseOptions, "BridgeEval.cs");
        var trees = new List<SyntaxTree> { sourceTree };

        if (manifest.GlobalUsings.Length > 0)
        {
            var imports = string.Join(Environment.NewLine, manifest.GlobalUsings.Select(static x => $"global using {x};"));
            trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(imports, Encoding.UTF8), ParseOptions, "BridgeGlobalUsings.g.cs"));
        }

        var references = new List<MetadataReference>(manifest.AssemblyPaths.Length);

        for (var i = 0; i < manifest.AssemblyPaths.Length; i++)
        {
            var path = manifest.AssemblyPaths[i];

            if (File.Exists(path))
                references.Add(MetadataReference.CreateFromFile(path));
        }

        var compilation = CSharpCompilation.Create(
            "AlvorKit.Bridge.Eval." + Guid.NewGuid().ToString("N"),
            trees,
            references,
            new(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Debug,
                allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable));

        var entryType = FindCommandEntryType(compilation, sourceTree);

        using var assembly = new MemoryStream();
        using var symbols = new MemoryStream();
        var emitResult = compilation.Emit(
            assembly,
            symbols,
            options: new(debugInformationFormat: DebugInformationFormat.PortablePdb));

        if (!emitResult.Success)
        {
            var errors = emitResult.Diagnostics
                .Where(static d => d.Severity == DiagnosticSeverity.Error)
                .Select(static d => d.ToString());
            var message = "Bridge eval compilation failed:" + Environment.NewLine + string.Join(Environment.NewLine, errors);
            throw new InvalidOperationException(message);
        }

        return new(assembly.ToArray(), symbols.ToArray(), entryType);
    }

    private static string FindCommandEntryType(CSharpCompilation compilation, SyntaxTree sourceTree)
    {
        var contract = compilation.GetTypeByMetadataName(typeof(IBridgeEvalCommand).FullName!)
            ?? throw new InvalidOperationException($"Compilation could not resolve {nameof(IBridgeEvalCommand)}.");
        var model = compilation.GetSemanticModel(sourceTree);
        var commands = sourceTree.GetRoot()
            .DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .Select(x => model.GetDeclaredSymbol(x))
            .OfType<INamedTypeSymbol>()
            .Where(x => x.TypeKind == TypeKind.Class
                && x.ContainingType == null
                && !x.IsAbstract
                && x.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, contract)))
            .ToArray();

        if (commands.Length != 1)
        {
            var msg = $"Eval source must declare one concrete top-level {nameof(IBridgeEvalCommand)}; found {commands.Length}.";
            throw new InvalidOperationException(msg);
        }

        var command = commands[0];
        return command.ContainingNamespace.IsGlobalNamespace
            ? command.MetadataName
            : command.ContainingNamespace.ToDisplayString() + "." + command.MetadataName;
    }
}
