namespace AlvorKit;

/// <summary>Discovers a running loopback AlvorBridge session and executes authenticated HTTP requests against it.</summary>
internal class BridgeHttpClient : IDisposable
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly BridgeSessionManifest session;

    /// <summary>Creates a client bound to <paramref name="session"/>.</summary>
    internal BridgeHttpClient(BridgeSessionManifest session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
    }

    /// <summary>Gets the active session manifest bound to this client.</summary>
    internal BridgeSessionManifest Session => session;

    /// <summary>Resolves the requested session, or auto-selects when exactly one live Bridge session is running.</summary>
    internal static BridgeSessionManifest ResolveSession(string? selector, string? discoveryDir)
    {
        var discovery = string.IsNullOrWhiteSpace(discoveryDir)
            ? new BridgeDiscovery()
            : new BridgeDiscovery(Path.GetFullPath(discoveryDir));

        if (!string.IsNullOrWhiteSpace(selector))
            return discovery.Find(selector);

        var active = discovery.List();

        if (active.Length == 0)
            throw new InvalidOperationException("No running AlvorBridge sessions were found.");

        if (active.Length == 1)
            return active[0];

        var names = string.Join(", ", active.Select(static s => $"{s.Name} ({s.SessionId[..8]})"));
        throw new InvalidOperationException($"Multiple AlvorBridge sessions are running ({names}); pass --session <name|id>.");
    }

    /// <summary>Executes a GET request and returns the raw UTF-8 JSON body.</summary>
    internal Task<string> GetRawAsync(string pathAndQuery, CancellationToken cancellationToken) =>
        SendRawAsync(HttpMethod.Get, pathAndQuery, null, cancellationToken);

    /// <summary>Executes a GET request and deserializes its JSON response into <typeparamref name="T"/>.</summary>
    internal async Task<T> GetAsync<T>(string pathAndQuery, CancellationToken cancellationToken)
    {
        var raw = await GetRawAsync(pathAndQuery, cancellationToken);
        return JsonSerializer.Deserialize<T>(raw, BridgeCliJson.Compact)
            ?? throw new InvalidOperationException($"Bridge endpoint '{pathAndQuery}' returned null JSON.");
    }

    /// <summary>Executes an authenticated POST request with an optional typed payload and returns the raw JSON response.</summary>
    internal Task<string> PostRawAsync(string pathAndQuery, object? payload, CancellationToken cancellationToken) =>
        SendRawAsync(HttpMethod.Post, pathAndQuery, payload, cancellationToken);

    /// <summary>Executes an authenticated POST request and deserializes its JSON response into <typeparamref name="T"/>.</summary>
    internal async Task<T> PostAsync<T>(string pathAndQuery, object? payload, CancellationToken cancellationToken)
    {
        var raw = await PostRawAsync(pathAndQuery, payload, cancellationToken);
        return JsonSerializer.Deserialize<T>(raw, BridgeCliJson.Compact)
            ?? throw new InvalidOperationException($"Bridge endpoint '{pathAndQuery}' returned null JSON.");
    }

    /// <summary>Executes an authenticated DELETE request and returns the raw JSON response.</summary>
    internal Task<string> DeleteRawAsync(string pathAndQuery, CancellationToken cancellationToken) =>
        SendRawAsync(HttpMethod.Delete, pathAndQuery, null, cancellationToken);

    /// <summary>Resolves a scope selector into its active id and optional required scope attribute type name.</summary>
    internal async Task<(long Id, string? AttributeType)> ResolveScopeAsync(
        string? selector,
        CancellationToken cancellationToken)
    {
        var raw = await GetRawAsync("/api/scopes", cancellationToken);
        using var doc = JsonDocument.Parse(raw);
        var nodes = doc.RootElement.GetProperty("nodes");
        var explicitId = !string.IsNullOrWhiteSpace(selector) && long.TryParse(selector, out var parsed) && parsed > 0
            ? parsed
            : (long?)null;
        var matches = new List<(long Id, string ScopeType, string? AttributeType, string? Label, int EntCount)>();

        foreach (var node in nodes.EnumerateArray())
        {
            if (node.GetProperty("lifecycle").GetString() != "Active")
                continue;

            var id = node.GetProperty("id").GetInt64();
            var scopeType = node.GetProperty("scopeType").GetString() ?? "";
            var attrType = node.TryGetProperty("attributeType", out var ap) && ap.ValueKind == JsonValueKind.String
                ? ap.GetString()
                : null;
            var label = node.TryGetProperty("label", out var lp) && lp.ValueKind == JsonValueKind.String ? lp.GetString() : null;
            var entCount = node.TryGetProperty("entCount", out var ep) && ep.ValueKind == JsonValueKind.Number ? ep.GetInt32() : 0;

            if (explicitId.HasValue)
            {
                if (id == explicitId.Value)
                    return (id, attrType);

                continue;
            }

            if (string.IsNullOrWhiteSpace(selector)
                || string.Equals(label, selector, StringComparison.OrdinalIgnoreCase)
                || string.Equals(scopeType, selector, StringComparison.OrdinalIgnoreCase)
                || string.Equals(ShortType(scopeType), selector, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add((id, scopeType, attrType, label, entCount));
            }
        }

        if (explicitId.HasValue)
            return (explicitId.Value, null);

        if (matches.Count == 0)
            throw new InvalidOperationException($"No active scope matches '{selector ?? "<default>"}'.");

        if (string.IsNullOrWhiteSpace(selector))
        {
            for (var i = matches.Count - 1; i >= 0; i--)
            {
                if (matches[i].EntCount > 0)
                    return (matches[i].Id, matches[i].AttributeType);
            }

            return (matches[^1].Id, matches[^1].AttributeType);
        }

        if (matches.Count == 1)
            return (matches[0].Id, matches[0].AttributeType);

        var list = string.Join(", ", matches.Select(static m => $"#{m.Id} {ShortType(m.ScopeType)}"));
        throw new InvalidOperationException($"Scope selector '{selector}' matched multiple active scopes ({list}); pass a numeric id.");
    }

    /// <summary>Resolves a scope selector (numeric id, label, or short/full scope type name) against <c>GET /api/scopes</c>.</summary>
    internal async Task<long> ResolveScopeIdAsync(string? selector, CancellationToken cancellationToken) =>
        (await ResolveScopeAsync(selector, cancellationToken)).Id;

    /// <summary>Disposes the underlying HTTP client.</summary>
    public void Dispose() => http.Dispose();

    private async Task<string> SendRawAsync(
        HttpMethod method,
        string pathAndQuery,
        object? payload,
        CancellationToken cancellationToken)
    {
        var uri = session.Url.TrimEnd('/') + pathAndQuery;
        using var message = new HttpRequestMessage(method, uri);
        message.Headers.Add("X-Bridge-Token", session.Token);

        if (payload != null)
        {
            var json = payload is string rawJson
                ? rawJson
                : JsonSerializer.Serialize(payload, BridgeCliJson.Compact);
            message.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        using var response = await http.SendAsync(message, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Bridge {method} {pathAndQuery} failed ({(int)response.StatusCode}): {body}");

        return body;
    }

    private static string ShortType(string fullName)
    {
        var dot = fullName.LastIndexOf('.');
        return dot >= 0 ? fullName[(dot + 1)..] : fullName;
    }
}
