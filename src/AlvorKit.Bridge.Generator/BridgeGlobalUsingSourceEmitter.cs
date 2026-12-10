namespace AlvorKit;

/// <summary>Emits assembly metadata attributes for one compilation's distinct <c>global using</c> clauses.</summary>
internal static class BridgeGlobalUsingSourceEmitter
{
    /// <summary>Renders the generated <c>BridgeGlobalUsings.g.cs</c> source for <paramref name="clauses"/>.</summary>
    internal static string Emit(IEnumerable<string> clauses)
    {
        var distinct = new SortedSet<string>(clauses, StringComparer.Ordinal);
        var attributes = string.Join(
            "\n",
            distinct.Select(static clause =>
                BridgeGeneratorTemplate.Render(
                    "global-using-attribute.csfrag.tmpl",
                    ("Clause", SymbolDisplay.FormatLiteral(clause, true)))
                .TrimEnd()));

        return BridgeGeneratorTemplate.Render("global-usings.cs.tmpl", ("Attributes", attributes));
    }
}
