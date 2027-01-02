namespace AlvorKit;

/// <summary>Detects single-file ordinary method-body edits eligible for Tier A Roslyn <c>EmitDifference</c> updates.</summary>
internal static class WorkbenchEncValidator
{
    /// <summary>Attempts to extract a valid list of method-body <see cref="SemanticEdit"/>s between two syntax trees.</summary>
    internal static bool TryCollectMethodBodyEdits(
        string oldSource,
        string newSource,
        SemanticModel oldModel,
        SemanticModel newModel,
        out SemanticEdit[] edits,
        out string? reason)
    {
        var oldRoot = (CompilationUnitSyntax)oldModel.SyntaxTree.GetRoot();
        var newRoot = (CompilationUnitSyntax)newModel.SyntaxTree.GetRoot();
        var oldMethods = oldRoot.DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        var newMethods = newRoot.DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();

        if (oldMethods.Length != newMethods.Length || oldMethods.Length == 0)
        {
            edits = [];
            reason = "Method declarations were added, removed, or reordered.";
            return false;
        }

        List<(MethodDeclarationSyntax Old, MethodDeclarationSyntax New)> changed = [];

        for (var i = 0; i < oldMethods.Length; i++)
        {
            var oldBody = GetBody(oldMethods[i]);
            var newBody = GetBody(newMethods[i]);

            if (oldBody == null || newBody == null)
            {
                edits = [];
                reason = "Abstract or partial method without body cannot be patched via EnC.";
                return false;
            }

            if (oldBody.ToFullString() != newBody.ToFullString())
                changed.Add((oldMethods[i], newMethods[i]));
        }

        if (changed.Count != 1)
        {
            edits = [];
            reason = $"Expected 1 changed method body for Tier A EnC, found {changed.Count}.";
            return false;
        }

        var (oldMethod, newMethod) = changed[0];
        var oldBodyNode = GetBody(oldMethod)!;
        var newBodyNode = GetBody(newMethod)!;

        if (oldSource[..oldBodyNode.SpanStart] != newSource[..newBodyNode.SpanStart]
            || oldSource[oldBodyNode.Span.End..] != newSource[newBodyNode.Span.End..])
        {
            edits = [];
            reason = "Source outside the edited method body changed.";
            return false;
        }

        if (!IsSupportedBody(newMethod, newBodyNode, out reason))
        {
            edits = [];
            return false;
        }

        var oldSymbol = oldModel.GetDeclaredSymbol(oldMethod);
        var newSymbol = newModel.GetDeclaredSymbol(newMethod);

        if (oldSymbol == null || newSymbol == null)
        {
            edits = [];
            reason = "Could not resolve Roslyn method symbols for EnC diff.";
            return false;
        }

        if (oldSymbol.MethodKind != MethodKind.Ordinary || oldSymbol.IsGenericMethod || oldSymbol.ContainingType.IsGenericType)
        {
            edits = [];
            reason = "Generic or non-ordinary methods route through Tier B collectible reload.";
            return false;
        }

        edits = [new SemanticEdit(SemanticEditKind.Update, oldSymbol, newSymbol, null, null, default)];
        reason = null;
        return true;
    }

    private static SyntaxNode? GetBody(MethodDeclarationSyntax method) =>
        method.Body ?? (SyntaxNode?)method.ExpressionBody;

    private static bool IsSupportedBody(MethodDeclarationSyntax method, SyntaxNode body, out string? reason)
    {
        if (method.Modifiers.Any(SyntaxKind.AsyncKeyword) || method.Modifiers.Any(SyntaxKind.UnsafeKeyword))
        {
            reason = "Async and unsafe methods route through Tier B collectible reload.";
            return false;
        }

        foreach (var node in body.DescendantNodesAndSelf())
        {
            if (node is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax
                or AnonymousObjectCreationExpressionSyntax
                or StackAllocArrayCreationExpressionSyntax
                or PointerTypeSyntax
                or FunctionPointerTypeSyntax
                or UnsafeStatementSyntax
                or AwaitExpressionSyntax
                or YieldStatementSyntax)
            {
                reason = "Closure, lambda, local function, or iterator edit routes through Tier B collectible reload.";
                return false;
            }
        }

        reason = null;
        return true;
    }
}
