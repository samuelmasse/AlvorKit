namespace AlvorKit;

/// <summary>Metadata for a saved ECS baseline snapshot captured by <c>POST /api/scopes/{id}/snapshots</c>.</summary>
/// <param name="SnapshotId">Unique identifier passed to <c>POST /api/scopes/{id}/diff</c>.</param>
/// <param name="ScopeId">Tracked injector scope identifier that was captured.</param>
/// <param name="EntId">Single Ent identifier when this snapshot captures one Ent, or null for whole-scope snapshots.</param>
/// <param name="CapturedUtc">UTC timestamp when the baseline snapshot was captured.</param>
/// <param name="EntCount">Number of live Ents stored in the baseline.</param>
public record BridgeDiffSnapshotInfo(
    string SnapshotId,
    long ScopeId,
    string? EntId,
    DateTimeOffset CapturedUtc,
    int EntCount);

/// <summary>Single component delta reported inside <see cref="BridgeEntDiff"/>.</summary>
/// <param name="Name">Component display name.</param>
/// <param name="Status">Delta kind (<c>added</c>, <c>removed</c>, or <c>changed</c>).</param>
/// <param name="Before">Formatted value in the baseline snapshot, or null when added.</param>
/// <param name="After">Formatted value in live state, or null when removed.</param>
public record BridgeComponentDiff(string Name, string Status, string? Before, string? After);

/// <summary>Per-Ent delta reported by <c>POST /api/scopes/{id}/diff</c>.</summary>
/// <param name="EntId">Bridge Ent identifier.</param>
/// <param name="Label">Optional human-readable Ent label.</param>
/// <param name="Kind">Optional Ent kind badge.</param>
/// <param name="Status">Delta kind (<c>added</c>, <c>removed</c>, or <c>changed</c>).</param>
/// <param name="Changes">Component-level diffs for changed Ents (empty for whole-Ent additions/removals).</param>
public record BridgeEntDiff(
    string EntId,
    string? Label,
    string? Kind,
    string Status,
    BridgeComponentDiff[] Changes);

/// <summary>Comparison between a saved baseline snapshot and the current live scope state.</summary>
/// <param name="SnapshotId">Identifier of the baseline snapshot compared against.</param>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="EntId">Target Ent identifier if this was a single-Ent snapshot, or null for whole-scope diffs.</param>
/// <param name="CapturedUtc">UTC timestamp of the baseline snapshot.</param>
/// <param name="ComparedUtc">UTC timestamp when the live diff was computed.</param>
/// <param name="AddedEnts">Count of Ents present live but absent in the baseline.</param>
/// <param name="RemovedEnts">Count of Ents present in the baseline but absent live.</param>
/// <param name="ChangedEnts">Count of Ents present in both snapshots with at least one changed component.</param>
/// <param name="Diffs">Ordered list of Ent-level diffs.</param>
public record BridgeDiffResult(
    string SnapshotId,
    long ScopeId,
    string? EntId,
    DateTimeOffset CapturedUtc,
    DateTimeOffset ComparedUtc,
    int AddedEnts,
    int RemovedEnts,
    int ChangedEnts,
    BridgeEntDiff[] Diffs);
