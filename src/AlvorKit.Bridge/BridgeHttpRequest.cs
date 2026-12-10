namespace AlvorKit;

/// <summary>Parsed HTTP/1.1 request line, headers, and optional request body accepted by the loopback AlvorBridge server.</summary>
/// <param name="Method">HTTP method token such as GET, POST, PATCH, or DELETE.</param>
/// <param name="Path">Normalized request path without query string.</param>
/// <param name="Query">Raw query string excluding the leading question mark.</param>
/// <param name="Headers">Case-insensitive map of HTTP request headers.</param>
/// <param name="Body">Raw UTF-8 request payload bytes when a body was supplied.</param>
internal record BridgeHttpRequest(
    string Method,
    string Path,
    string Query,
    Dictionary<string, string> Headers,
    byte[] Body)
{
    /// <summary>Attempts to parse the request body as a JSON document, returning null when the body is empty.</summary>
    internal bool TryParseJson(out JsonDocument? document, out string? error)
    {
        if (Body.Length == 0)
        {
            document = null;
            error = null;
            return true;
        }

        try
        {
            document = JsonDocument.Parse(Body);
            error = null;
            return true;
        }
        catch (JsonException exception)
        {
            document = null;
            error = $"Invalid JSON request body: {exception.Message}";
            return false;
        }
    }
    /// <summary>Returns whether the query string sets <paramref name="key"/> to a truthy flag value.</summary>
    internal bool HasQueryFlag(string key)
    {
        if (Query.Length == 0)
            return false;

        foreach (var pair in Query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');

            if (separator < 0)
            {
                if (pair.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return true;

                continue;
            }

            if (!pair.AsSpan(0, separator).Equals(key, StringComparison.OrdinalIgnoreCase))
                continue;

            var value = pair.AsSpan(separator + 1);
            return value.Equals("1", StringComparison.Ordinal) || value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    /// <summary>Returns the URL-decoded query string value for <paramref name="key"/>, or null when absent.</summary>
    internal string? GetQueryString(string key)
    {
        if (Query.Length == 0)
            return null;

        foreach (var pair in Query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');

            if (separator <= 0 || !pair.AsSpan(0, separator).Equals(key, StringComparison.OrdinalIgnoreCase))
                continue;

            var raw = pair[(separator + 1)..].Replace('+', ' ');
            return Uri.UnescapeDataString(raw);
        }

        return null;
    }

    /// <summary>Parses a non-negative 64-bit integer query parameter, returning zero when absent or invalid.</summary>
    internal long GetQueryInt64(string key)
    {
        if (Query.Length == 0)
            return 0;

        foreach (var pair in Query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');

            if (separator <= 0 || !pair.AsSpan(0, separator).Equals(key, StringComparison.OrdinalIgnoreCase))
                continue;

            return long.TryParse(pair.AsSpan(separator + 1), out var parsed) && parsed > 0 ? parsed : 0;
        }

        return 0;
    }
}
