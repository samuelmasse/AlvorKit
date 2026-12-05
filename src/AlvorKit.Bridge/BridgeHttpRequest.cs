namespace AlvorKit;

/// <summary>Parsed HTTP/1.1 request line and headers accepted by the loopback AlvorBridge server.</summary>
/// <param name="Method">HTTP method token such as GET.</param>
/// <param name="Path">Normalized request path without query string.</param>
/// <param name="Query">Raw query string excluding the leading question mark.</param>
/// <param name="Headers">Case-insensitive map of HTTP request headers.</param>
internal record BridgeHttpRequest(
    string Method,
    string Path,
    string Query,
    Dictionary<string, string> Headers)
{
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
}
