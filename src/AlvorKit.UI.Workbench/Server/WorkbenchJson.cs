namespace AlvorKit;

/// <summary>Shared JSON serialization options for workbench APIs, SSE frames, and discovery manifests.</summary>
public static class WorkbenchJson
{
    /// <summary>Compact camelCase serializer options used for HTTP payloads and SSE events.</summary>
    public static readonly JsonSerializerOptions Compact = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>Indented camelCase serializer options used for discovery manifest files and audit JSON outputs.</summary>
    public static readonly JsonSerializerOptions Indented = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };
}
