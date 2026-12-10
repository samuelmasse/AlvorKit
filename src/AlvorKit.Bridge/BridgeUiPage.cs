namespace AlvorKit;

/// <summary>Loads the embedded AlvorBridge browser UI page and injects the active session token.</summary>
internal static class BridgeUiPage
{
    private const string ResourceName = "AlvorKit.Bridge.index.html";
    private const string TokenPlaceholder = "<!--BRIDGE_TOKEN-->";

    private static readonly string Template = LoadTemplate();

    /// <summary>Renders the single-page AlvorBridge Deck HTML with <paramref name="token"/> embedded for loopback writes.</summary>
    internal static byte[] RenderHtml(string token)
    {
        var meta = $"<meta name=\"bridge-token\" content=\"{token}\" />";
        var html = Template.Contains(TokenPlaceholder, StringComparison.Ordinal)
            ? Template.Replace(TokenPlaceholder, meta, StringComparison.Ordinal)
            : Template.Replace("</head>", $"  {meta}\n</head>", StringComparison.Ordinal);
        return Encoding.UTF8.GetBytes(html);
    }

    private static string LoadTemplate()
    {
        using var stream = typeof(BridgeUiPage).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded AlvorBridge UI resource '{ResourceName}'.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
