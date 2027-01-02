namespace AlvorKit;

/// <summary>Minimal loopback HTTP/1.1 request parser, security guard, and SSE response writer.</summary>
internal static class BridgeHttp
{
    private const int MaxHeaderBytes = 16 * 1024;
    private const int MaxBodyBytes = 16 * 1024 * 1024;
    private const int HeaderReadTimeoutMs = 5_000;

    private static readonly byte[] HeaderTerminator = "\r\n\r\n"u8.ToArray();
    private static readonly byte[] SsePing = ": ping\n\n"u8.ToArray();

    /// <summary>Reads and parses one HTTP/1.1 request header block and optional fixed-length body from <paramref name="stream"/>.</summary>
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
            {
                var parsed = ParseHeaders(Encoding.ASCII.GetString(buffer, 0, end));

                if (parsed == null)
                    return null;

                var bodyStart = end + HeaderTerminator.Length;
                var body = await ReadBodyAsync(stream, parsed.Headers, buffer, bodyStart, total - bodyStart, timeout.Token);

                if (body == null)
                    return null;

                return parsed with { Body = body };
            }
        }

        return null;
    }

    /// <summary>Verifies that <paramref name="request"/> carries the expected per-session bearer token.</summary>
    internal static bool HasValidToken(BridgeHttpRequest request, string expectedToken)
    {
        if (string.IsNullOrEmpty(expectedToken))
            return false;

        string? supplied = null;

        if (request.Headers.TryGetValue("X-Bridge-Token", out var headerToken))
            supplied = headerToken;
        else if (request.Headers.TryGetValue("Authorization", out var auth) &&
            auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            supplied = auth[7..].Trim();

        if (string.IsNullOrEmpty(supplied))
            return false;

        var left = Encoding.UTF8.GetBytes(supplied);
        var right = Encoding.UTF8.GetBytes(expectedToken);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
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
    internal static Task WriteSseEventAsync<T>(
        Stream stream, string eventName, T payload, CancellationToken cancellationToken) =>
        WriteSseRawEventAsync(stream, eventName, JsonSerializer.Serialize(payload, BridgeJson.Compact), cancellationToken);

    /// <summary>Writes one named Server-Sent Event carrying a pre-serialized JSON payload.</summary>
    internal static async Task WriteSseRawEventAsync(
        Stream stream, string eventName, string jsonPayload, CancellationToken cancellationToken)
    {
        var frame = Encoding.UTF8.GetBytes($"event: {eventName}\ndata: {jsonPayload}\n\n");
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

        return new(method, path, query, headers, []);
    }

    private static async Task<byte[]?> ReadBodyAsync(
        Stream stream,
        Dictionary<string, string> headers,
        byte[] headerBuffer,
        int bodyOffset,
        int bufferedLength,
        CancellationToken cancellationToken)
    {
        if (!headers.TryGetValue("Content-Length", out var rawLength))
            return [];

        if (!int.TryParse(rawLength, NumberStyles.Integer, CultureInfo.InvariantCulture, out var contentLength)
            || contentLength < 0 || contentLength > MaxBodyBytes)
            return null;

        if (contentLength == 0)
            return [];

        var body = new byte[contentLength];
        var copied = Math.Min(bufferedLength, contentLength);

        if (copied > 0)
            headerBuffer.AsSpan(bodyOffset, copied).CopyTo(body);

        while (copied < contentLength)
        {
            var read = await stream.ReadAsync(body.AsMemory(copied, contentLength - copied), cancellationToken);

            if (read == 0)
                return null;

            copied += read;
        }

        return body;
    }

    private static bool IsLoopbackHost(string host, int port) =>
        host.Equals($"127.0.0.1:{port}", StringComparison.OrdinalIgnoreCase)
        || host.Equals($"localhost:{port}", StringComparison.OrdinalIgnoreCase);

    private static bool IsLoopbackOrigin(string origin, int port) =>
        origin.Equals($"http://127.0.0.1:{port}", StringComparison.OrdinalIgnoreCase)
        || origin.Equals($"http://localhost:{port}", StringComparison.OrdinalIgnoreCase);
}
