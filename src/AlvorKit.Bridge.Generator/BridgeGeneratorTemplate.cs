namespace AlvorKit;

/// <summary>Loads and renders embedded AlvorBridge source generator templates.</summary>
internal static class BridgeGeneratorTemplate
{
    private const string ResourcePrefix = "AlvorKit.Bridge.Generator.Templates.";
    private static readonly Regex PlaceholderPattern = new(@"\{\{(?<name>[A-Za-z0-9_.-]+)\}\}", RegexOptions.Compiled);

    /// <summary>Renders embedded template <paramref name="templateName"/> with the supplied placeholder bindings.</summary>
    internal static string Render(string templateName, params (string Name, string Value)[] values)
    {
        var byName = values.ToDictionary(static v => v.Name, static v => v.Value, StringComparer.Ordinal);
        return PlaceholderPattern.Replace(
            Read(templateName),
            match => byName.TryGetValue(match.Groups["name"].Value, out var value)
                ? value
                : throw new InvalidOperationException($"Template '{templateName}' has no value for placeholder '{match.Value}'."));
    }

    private static string Read(string templateName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = ResourcePrefix + templateName;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded template '{templateName}' was not found.", resourceName);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
