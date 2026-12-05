namespace AlvorKit;

/// <summary>Loads the embedded AlvorBridge browser UI page once for reuse across requests.</summary>
internal static class BridgeUiPage
{
    private const string ResourceName = "AlvorKit.Bridge.index.html";

    private static readonly byte[] CachedHtml = LoadHtml();

    /// <summary>Gets the UTF-8 encoded single-page AlvorBridge UI bytes.</summary>
    internal static ReadOnlyMemory<byte> Html => CachedHtml;

    private static byte[] LoadHtml()
    {
        using var stream = typeof(BridgeUiPage).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded AlvorBridge UI resource '{ResourceName}'.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
