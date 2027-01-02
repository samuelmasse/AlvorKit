namespace AlvorKit;

/// <summary>Loopback HTTP/1.1 parser, token and host security guard, and SSE writer for <see cref="WorkbenchServer"/>.</summary>
internal static class WorkbenchHttp
{
    /// <summary>HTTP header carrying the per-session capability token for mutating workbench requests.</summary>
    internal const string TokenHeaderName = "X-Workbench-Token";
    private const int MaxHeaderBytes = 16 * 1024;
    private const int MaxBodyBytes = 16 * 1024 * 1024;
    private const int HeaderReadTimeoutMs = 5_000;

    private static readonly byte[] HeaderTerminator = "\r\n\r\n"u8.ToArray();
    private static readonly byte[] SsePing = ": ping\n\n"u8.ToArray();

    /// <summary>Reads and parses one HTTP/1.1 request from <paramref name="stream"/>.</summary>
    internal static async Task<WorkbenchHttpRequest?> ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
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
                return body == null ? null : parsed with { Body = body };
            }
        }

        return null;
    }

    /// <summary>Verifies <c>X-Workbench-Token</c> or <c>Authorization: Bearer</c> using constant-time byte comparison.</summary>
    internal static bool HasValidToken(WorkbenchHttpRequest request, string expectedToken)
    {
        if (string.IsNullOrEmpty(expectedToken))
            return false;

        string? supplied = null;

        if (request.Headers.TryGetValue(TokenHeaderName, out var headerToken))
            supplied = headerToken;
        else if (request.Headers.TryGetValue("Authorization", out var auth)
            && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            supplied = auth[7..].Trim();

        if (string.IsNullOrEmpty(supplied))
            return false;

        var left = Encoding.UTF8.GetBytes(supplied);
        var right = Encoding.UTF8.GetBytes(expectedToken);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    /// <summary>Verifies loopback <c>Host</c> binding and rejects cross-site browser access.</summary>
    internal static bool IsAllowedLoopbackRequest(WorkbenchHttpRequest request, int boundPort)
    {
        if (!request.Headers.TryGetValue("Host", out var host) || !IsLoopbackHost(host, boundPort))
            return false;

        if (request.Headers.TryGetValue("Sec-Fetch-Site", out var fetchSite)
            && fetchSite.Equals("cross-site", StringComparison.OrdinalIgnoreCase))
            return false;

        if (request.Headers.TryGetValue("Origin", out var origin) && !IsLoopbackOrigin(origin, boundPort))
            return false;

        return true;
    }

    /// <summary>Writes a fixed-length HTTP/1.1 response.</summary>
    internal static async Task WriteResponseAsync(
        Stream stream,
        int statusCode,
        string reasonPhrase,
        string contentType,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        var sb = new StringBuilder(256);
        sb.Append("HTTP/1.1 ").Append(statusCode).Append(' ').Append(reasonPhrase).Append("\r\n");
        sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
        sb.Append("Content-Length: ").Append(body.Length).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        sb.Append("X-Content-Type-Options: nosniff\r\n");
        sb.Append("Connection: close\r\n\r\n");

        await stream.WriteAsync(Encoding.ASCII.GetBytes(sb.ToString()), cancellationToken);

        if (!body.IsEmpty)
            await stream.WriteAsync(body, cancellationToken);

        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Writes a compact camelCase JSON HTTP/1.1 response.</summary>
    internal static Task WriteJsonAsync<T>(
        Stream stream,
        int statusCode,
        string reasonPhrase,
        T payload,
        CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(payload, WorkbenchJson.Compact);
        return WriteResponseAsync(stream, statusCode, reasonPhrase, "application/json; charset=utf-8", body, cancellationToken);
    }

    /// <summary>Writes HTTP/1.1 headers beginning a Server-Sent Events stream.</summary>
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

    /// <summary>Writes one named Server-Sent Event carrying a pre-serialized JSON line.</summary>
    internal static async Task WriteSseRawEventAsync(
        Stream stream,
        string eventName,
        string jsonPayload,
        CancellationToken cancellationToken)
    {
        var frame = Encoding.UTF8.GetBytes($"event: {eventName}\ndata: {jsonPayload}\n\n");
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Writes an SSE keepalive comment.</summary>
    internal static async Task WriteSsePingAsync(Stream stream, CancellationToken cancellationToken)
    {
        await stream.WriteAsync(SsePing, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static WorkbenchHttpRequest? ParseHeaders(string raw)
    {
        var lines = raw.Split("\r\n");

        if (lines.Length == 0)
            return null;

        var parts = lines[0].Split(' ');

        if (parts.Length < 3)
            return null;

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

            headers[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim();
        }

        return new(parts[0], path, query, headers, []);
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
