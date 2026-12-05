namespace AlvorKit;

/// <summary>Shared JSON serialization settings for AlvorBridge HTTP payloads and manifests.</summary>
internal static class BridgeJson
{
    /// <summary>Compact camelCase serializer options used for API responses and SSE frames.</summary>
    internal static readonly JsonSerializerOptions Compact = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>Indented camelCase serializer options used for discovery manifest files.</summary>
    internal static readonly JsonSerializerOptions Manifest = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };
}
