namespace AlvorKit;

/// <summary>Captures a live JSON UI and scope snapshot from a running AlvorBridge session into a fixture file.</summary>
public static class WorkbenchFixtureCapture
{
    /// <summary>Connects to an AlvorBridge session and writes a combined scope and UI JSON fixture to <paramref name="outPath"/>.</summary>
    public static async Task<string> CaptureAsync(
        string outPath,
        string? sessionSelector,
        string? scopeSelector,
        CancellationToken ct)
    {
        var discovery = new BridgeDiscovery();
        BridgeSessionManifest session;

        if (!string.IsNullOrWhiteSpace(sessionSelector))
            session = discovery.Find(sessionSelector);
        else
        {
            var running = discovery.List();

            if (running.Length == 0)
                throw new InvalidOperationException("No running AlvorBridge sessions were found.");

            session = running[0];
        }

        using var http = new HttpClient { BaseAddress = new(session.Url), Timeout = TimeSpan.FromSeconds(15) };
        var scopesJson = await http.GetStringAsync("/api/scopes", ct);
        var scopesNode = JsonNode.Parse(scopesJson);
        var scopeId = ResolveScopeId(scopesNode, scopeSelector);

        var uiJson = await http.GetStringAsync($"/api/scopes/{scopeId}/ui", ct);
        var auditJson = await http.GetStringAsync($"/api/scopes/{scopeId}/ui/audit", ct);
        var entsJson = await http.GetStringAsync($"/api/scopes/{scopeId}/ents?limit=200", ct);

        var bundle = new JsonObject
        {
            ["capturedUtc"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            ["sessionName"] = session.Name,
            ["sessionId"] = session.SessionId,
            ["scopeId"] = scopeId,
            ["scopes"] = scopesNode,
            ["ui"] = JsonNode.Parse(uiJson),
            ["audit"] = JsonNode.Parse(auditJson),
            ["ents"] = JsonNode.Parse(entsJson),
        };

        var fullOut = Path.GetFullPath(outPath);
        var dir = Path.GetDirectoryName(fullOut);

        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(fullOut, bundle.ToJsonString(WorkbenchJson.Indented), Encoding.UTF8);
        return fullOut;
    }

    private static long ResolveScopeId(JsonNode? scopesNode, string? selector)
    {
        var array = scopesNode as JsonArray ?? scopesNode?["scopes"] as JsonArray;

        if (array == null || array.Count == 0)
            throw new InvalidOperationException("AlvorBridge reported no active scopes.");

        if (!string.IsNullOrWhiteSpace(selector))
        {
            if (long.TryParse(selector, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numericId))
                return numericId;

            foreach (var item in array)
            {
                if (item is not JsonObject obj)
                    continue;

                var label = obj["label"]?.ToString();
                var type = obj["type"]?.ToString();

                if (string.Equals(label, selector, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(type, selector, StringComparison.OrdinalIgnoreCase))
                {
                    if (long.TryParse(obj["id"]?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                        return id;
                }
            }

            throw new InvalidOperationException($"No AlvorBridge scope matched '{selector}'.");
        }

        if (array[0] is JsonObject first
            && long.TryParse(first["id"]?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var rootId))
            return rootId;

        throw new InvalidOperationException("Could not determine root scope ID from AlvorBridge.");
    }
}
