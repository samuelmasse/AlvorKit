namespace AlvorKit;

/// <summary>Parsed HTTP/1.1 request received by <see cref="WorkbenchServer"/>.</summary>
/// <param name="Method">HTTP method token such as <c>GET</c> or <c>POST</c>.</param>
/// <param name="Path">Normalized request path excluding query string.</param>
/// <param name="Query">Raw query string excluding leading question mark.</param>
/// <param name="Headers">Case-insensitive HTTP request headers.</param>
/// <param name="Body">Raw UTF-8 body bytes when present.</param>
internal record WorkbenchHttpRequest(
    string Method,
    string Path,
    string Query,
    Dictionary<string, string> Headers,
    byte[] Body)
{
    /// <summary>Deserializes the JSON request body into <typeparamref name="T"/>, returning a new default when empty.</summary>
    internal bool TryDeserializeJson<T>(out T? value, out string? error) where T : class
    {
        if (Body.Length == 0)
        {
            value = null;
            error = null;
            return true;
        }

        try
        {
            value = JsonSerializer.Deserialize<T>(Body, WorkbenchJson.Compact);
            error = null;
            return true;
        }
        catch (JsonException exception)
        {
            value = null;
            error = $"Invalid JSON request body: {exception.Message}";
            return false;
        }
    }
}
