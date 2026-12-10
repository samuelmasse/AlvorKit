namespace AlvorKit;

/// <summary>Shared JSON serializer options for AlvorBridge CLI requests, responses, and coordinator IPC.</summary>
internal static class BridgeCliJson
{
    /// <summary>Compact camelCase JSON options matching the AlvorBridge HTTP wire format.</summary>
    internal static readonly JsonSerializerOptions Compact = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Indented camelCase JSON options for human- and agent-readable stdout output.</summary>
    internal static readonly JsonSerializerOptions Pretty = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };
}
