namespace AlvorKit;

/// <summary>Minimal loopback HTTP/1.1 request parser, security guard, and SSE response writer.</summary>
internal static class BridgeHttp
{
    private const int MaxHeaderBytes = 16 * 1024;
    private const int HeaderReadTimeoutMs = 5_000;

    private static readonly byte[] HeaderTerminator = "\r\n\r\n"u8.ToArray();
    private static readonly byte[] SsePing = ": ping\n\n"u8.ToArray();

    /// <summary>Reads and parses one HTTP/1.1 request header block from <paramref name="stream"/>.</summary>
    internal static async Task<BridgeHttpRequest?> ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(HeaderReadTimeoutMs);

        var buffer = new byte[MaxHeaderBytes];
        var total = 0;

        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), timeout.Token);

            if (read == 0)
                return null;

            total += read;
            var end = buffer.AsSpan(0, total).IndexOf(HeaderTerminator);

            if (end >= 0)
                return ParseHeaders(Encoding.ASCII.GetString(buffer, 0, end));
        }

        return null;
    }

    /// <summary>Verifies loopback host binding and rejects cross-site browser access.</summary>
    internal static bool IsAllowedLoopbackRequest(BridgeHttpRequest request, int boundPort)
    {
        if (!request.Headers.TryGetValue("Host", out var host) || !IsLoopbackHost(host, boundPort))
            return false;

        if (request.Headers.TryGetValue("Sec-Fetch-Site", out var fetchSite)
            && fetchSite.Equals("cross-site", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (request.Headers.TryGetValue("Origin", out var origin) && !IsLoopbackOrigin(origin, boundPort))
            return false;

        return true;
    }

    /// <summary>Writes a complete HTTP/1.1 response with a fixed byte payload.</summary>
    internal static async Task WriteResponseAsync(
        Stream stream,
        int statusCode,
        string reasonPhrase,
        string contentType,
        ReadOnlyMemory<byte> body,
        string? extraHeaders,
        CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(256);
        sb.Append("HTTP/1.1 ").Append(statusCode).Append(' ').Append(reasonPhrase).Append("\r\n");
        sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
        sb.Append("Content-Length: ").Append(body.Length).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        sb.Append("X-Content-Type-Options: nosniff\r\n");

        if (extraHeaders != null)
            sb.Append(extraHeaders);

        sb.Append("Connection: close\r\n\r\n");

        var headerBytes = Encoding.ASCII.GetBytes(sb.ToString());
        await stream.WriteAsync(headerBytes, cancellationToken);

        if (!body.IsEmpty)
            await stream.WriteAsync(body, cancellationToken);

        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Writes a UTF-8 JSON HTTP/1.1 response.</summary>
    internal static Task WriteJsonAsync<T>(
        Stream stream,
        int statusCode,
        string reasonPhrase,
        T payload,
        CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(payload, BridgeJson.Compact);
        return WriteResponseAsync(stream, statusCode, reasonPhrase, "application/json; charset=utf-8", body, null, cancellationToken);
    }

    /// <summary>Writes the HTTP/1.1 response header block for a Server-Sent Events stream.</summary>
    internal static async Task WriteSseHeadersAsync(Stream stream, CancellationToken cancellationToken)
    {
        const string Headers =
            "HTTP/1.1 200 OK\r\n" +
            "Content-Type: text/event-stream; charset=utf-8\r\n" +
            "Cache-Control: no-cache\r\n" +
            "X-Content-Type-Options: nosniff\r\n" +
            "Connection: keep-alive\r\n\r\n";

        await stream.WriteAsync(Encoding.ASCII.GetBytes(Headers), cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Writes one named Server-Sent Event carrying a compact JSON payload.</summary>
    internal static async Task WriteSseEventAsync<T>(
        Stream stream,
        string eventName,
        T payload,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(payload, BridgeJson.Compact);
        var frame = Encoding.UTF8.GetBytes($"event: {eventName}\ndata: {json}\n\n");
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Writes an SSE keepalive comment to detect disconnected clients.</summary>
    internal static async Task WriteSsePingAsync(Stream stream, CancellationToken cancellationToken)
    {
        await stream.WriteAsync(SsePing, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static BridgeHttpRequest? ParseHeaders(string raw)
    {
        var lines = raw.Split("\r\n");

        if (lines.Length == 0)
            return null;

        var parts = lines[0].Split(' ');

        if (parts.Length < 3)
            return null;

        var method = parts[0];
        var target = parts[1];
        var queryIndex = target.IndexOf('?');
        var path = queryIndex >= 0 ? target[..queryIndex] : target;
        var query = queryIndex >= 0 ? target[(queryIndex + 1)..] : "";
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 1; i < lines.Length; i++)
        {
            var colon = lines[i].IndexOf(':');

            if (colon <= 0)
                continue;

            var name = lines[i][..colon].Trim();
            var value = lines[i][(colon + 1)..].Trim();
            headers[name] = value;
        }

        return new(method, path, query, headers);
    }

    private static bool IsLoopbackHost(string host, int port) =>
        host.Equals($"127.0.0.1:{port}", StringComparison.OrdinalIgnoreCase)
        || host.Equals($"localhost:{port}", StringComparison.OrdinalIgnoreCase);

    private static bool IsLoopbackOrigin(string origin, int port) =>
        origin.Equals($"http://127.0.0.1:{port}", StringComparison.OrdinalIgnoreCase)
        || origin.Equals($"http://localhost:{port}", StringComparison.OrdinalIgnoreCase);
}
