namespace AlvorKit;

/// <summary>Describes one typed input parameter for a discoverable dev action.</summary>
/// <param name="Name">JSON property name expected inside the action's <c>args</c> object.</param>
/// <param name="Type">Scalar input hint (<c>string</c>, <c>int</c>, <c>float</c>, <c>bool</c>, <c>vec3</c>, or <c>enum</c>).</param>
/// <param name="Required">Whether the action requires this parameter to be provided.</param>
/// <param name="Description">Optional short help text for the parameter.</param>
/// <param name="Options">Optional allowed string values when <paramref name="Type"/> is <c>enum</c>.</param>
public record BridgeActionParam(
    string Name,
    string Type,
    bool Required,
    string? Description,
    string[]? Options);

/// <summary>Describes one discoverable dev action exposed by <c>GET /api/actions</c>.</summary>
/// <param name="Name">Unique command identifier used in <c>POST /api/actions/{name}</c>.</param>
/// <param name="Description">Short human-readable explanation of what the action does.</param>
/// <param name="Category">Optional grouping label (for example <c>World</c>, <c>Player</c>, <c>Script</c>).</param>
/// <param name="Params">Ordered parameter metadata accepted by the action.</param>
public record BridgeActionInfo(
    string Name,
    string Description,
    string? Category,
    BridgeActionParam[] Params);

/// <summary>Structured outcome returned by <c>POST /api/actions/{name}</c>.</summary>
/// <param name="Ok">Whether the action executed successfully.</param>
/// <param name="Message">Optional status or error summary.</param>
/// <param name="Data">Optional structured JSON payload returned by the action.</param>
public record BridgeActionResult(bool Ok, string? Message, object? Data);

/// <summary>Provider registering one or more typed dev actions invokable over AlvorBridge.</summary>
public interface IBridgeActionProvider
{
    /// <summary>Appends currently available action descriptors to <paramref name="actions"/>.</summary>
    void CollectActions(List<BridgeActionInfo> actions);

    /// <summary>Executes <paramref name="name"/> with JSON object <paramref name="args"/> on the frame thread.</summary>
    bool TryInvoke(string name, JsonElement args, out BridgeActionResult result);
}

/// <summary>Adapter exposing a single delegate-backed dev action as an <see cref="IBridgeActionProvider"/>.</summary>
/// <param name="info">Action schema descriptor.</param>
/// <param name="handler">Frame-thread callback invoked when the action runs.</param>
internal class BridgeDelegateActionProvider(BridgeActionInfo info, Func<JsonElement, BridgeActionResult> handler)
    : IBridgeActionProvider
{
    /// <inheritdoc />
    public void CollectActions(List<BridgeActionInfo> actions) => actions.Add(info);

    /// <inheritdoc />
    public bool TryInvoke(string name, JsonElement args, out BridgeActionResult result)
    {
        if (info.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            result = handler(args);
            return true;
        }

        result = null!;
        return false;
    }
}
