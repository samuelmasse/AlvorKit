namespace AlvorKit;

/// <summary>Bounded in-memory store of baseline ECS snapshots for before/after state diffing.</summary>
internal class BridgeDiffStore
{
    private const int MaxSnapshots = 16;
    private const int MaxScopeEnts = 4096;

    private readonly Lock gate = new();
    private readonly List<Baseline> baselines = [];
    private int nextId;

    /// <summary>Captures a baseline snapshot for <paramref name="scopeId"/> (or one Ent when <paramref name="entId"/> is set).</summary>
    internal BridgeDiffSnapshotInfo? Capture(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        string? entId)
    {
        var ents = CaptureCurrent(graph, entTable, extensions, scopeId, entId);

        if (ents == null)
            return null;

        var now = DateTimeOffset.UtcNow;

        lock (gate)
        {
            var id = $"snap-{++nextId}";

            if (baselines.Count >= MaxSnapshots)
                baselines.RemoveAt(0);

            baselines.Add(new(id, scopeId, entId, now, ents));
            return new(id, scopeId, entId, now, ents.Count);
        }
    }

    /// <summary>Compares live state for <paramref name="scopeId"/> against the baseline <paramref name="snapshotId"/>.</summary>
    internal BridgeDiffResult? Diff(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        string? snapshotId)
    {
        var baseline = FindBaseline(scopeId, snapshotId);

        if (baseline == null)
            return null;

        var current = CaptureCurrent(graph, entTable, extensions, scopeId, baseline.EntId);
        return current == null ? null : ComputeDiff(baseline, current);
    }

    private Baseline? FindBaseline(long scopeId, string? snapshotId)
    {
        lock (gate)
        {
            for (var i = baselines.Count - 1; i >= 0; i--)
            {
                var candidate = baselines[i];

                if (candidate.ScopeId != scopeId)
                    continue;

                if (string.IsNullOrEmpty(snapshotId) || candidate.Id.Equals(snapshotId, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
        }

        return null;
    }

    private static Dictionary<string, CapturedEnt>? CaptureCurrent(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        string? entId)
    {
        var node = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (node == null || !graph.TryGetActiveScope(node.Id, out var scope))
            return null;

        var result = new Dictionary<string, CapturedEnt>(StringComparer.Ordinal);

        if (!string.IsNullOrEmpty(entId))
        {
            var detail = BridgeEntInspector.InspectEnt(graph, entTable, extensions, scopeId, entId);

            if (detail != null)
                result[detail.Id] = ToCaptured(detail.Id, detail.Label, detail.Kind, detail.Components);

            return result;
        }

        BridgeScopeEcsCatalog.Collect(scope, out var arenas, out _);
        var captured = 0;

        for (var i = 0; i < arenas.Count && captured < MaxScopeEnts; i++)
        {
            var (arenaName, _, arenaType, arena) = arenas[i];

            if (!arena.IsAlive)
                continue;

            foreach (var ent in arena.Ents)
            {
                extensions.TryDescribe(scope, ent, out var desc);
                var id = entTable.GetOrAssignId(scopeId, ent, arenaName, arenaType, desc.Label, desc.Kind);
                var visitor = new BridgeEntDetailVisitor(scopeId, entTable, extensions);
                ent.Visit(visitor);
                result[id] = ToCaptured(id, desc.Label, desc.Kind, visitor.BuildSorted());
                captured++;

                if (captured >= MaxScopeEnts)
                    break;
            }
        }

        return result;
    }

    private static CapturedEnt ToCaptured(string id, string? label, string? kind, BridgeEntComponentInfo[] components)
    {
        var map = new Dictionary<string, CapturedComponent>(components.Length, StringComparer.Ordinal);

        for (var i = 0; i < components.Length; i++)
        {
            var c = components[i];
            var sig = c.Value.ValueKind != JsonValueKind.Undefined ? c.Value.GetRawText() : c.Display;
            map[c.Name] = new(c.Display, sig);
        }

        return new(id, label, kind, map);
    }

    private static BridgeDiffResult ComputeDiff(Baseline baseline, Dictionary<string, CapturedEnt> current)
    {
        List<BridgeEntDiff> diffs = [];
        int added = 0, removed = 0, changed = 0;

        foreach (var (id, live) in current)
        {
            if (!baseline.Ents.TryGetValue(id, out var prev))
            {
                added++;
                diffs.Add(new(id, live.Label, live.Kind, "added", []));
                continue;
            }

            var compDiffs = DiffComponents(prev.Components, live.Components);

            if (compDiffs.Length > 0)
            {
                changed++;
                diffs.Add(new(id, live.Label ?? prev.Label, live.Kind ?? prev.Kind, "changed", compDiffs));
            }
        }

        foreach (var (id, prev) in baseline.Ents)
        {
            if (!current.ContainsKey(id))
            {
                removed++;
                diffs.Add(new(id, prev.Label, prev.Kind, "removed", []));
            }
        }

        diffs.Sort(static (a, b) =>
        {
            var rank = StatusRank(a.Status).CompareTo(StatusRank(b.Status));
            return rank != 0 ? rank : StringComparer.Ordinal.Compare(a.EntId, b.EntId);
        });

        return new(
            baseline.Id,
            baseline.ScopeId,
            baseline.EntId,
            baseline.CapturedUtc,
            DateTimeOffset.UtcNow,
            added,
            removed,
            changed,
            [.. diffs]);
    }

    private static BridgeComponentDiff[] DiffComponents(
        Dictionary<string, CapturedComponent> before,
        Dictionary<string, CapturedComponent> after)
    {
        List<BridgeComponentDiff> changes = [];

        foreach (var (name, live) in after)
        {
            if (!before.TryGetValue(name, out var prev))
            {
                changes.Add(new(name, "added", null, live.Display));
                continue;
            }

            if (!string.Equals(prev.Signature, live.Signature, StringComparison.Ordinal))
            {
                var sameDisplay = string.Equals(prev.Display, live.Display, StringComparison.Ordinal);
                changes.Add(new(
                    name,
                    "changed",
                    sameDisplay ? prev.Signature : prev.Display,
                    sameDisplay ? live.Signature : live.Display));
            }
        }

        foreach (var (name, prev) in before)
        {
            if (!after.ContainsKey(name))
                changes.Add(new(name, "removed", prev.Display, null));
        }

        changes.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.Name, b.Name));
        return [.. changes];
    }

    private static int StatusRank(string status) => status switch
    {
        "changed" => 0,
        "added" => 1,
        _ => 2,
    };

    private readonly record struct CapturedComponent(string Display, string Signature);
    private record CapturedEnt(string EntId, string? Label, string? Kind, Dictionary<string, CapturedComponent> Components);
    private record Baseline(
        string Id,
        long ScopeId,
        string? EntId,
        DateTimeOffset CapturedUtc,
        Dictionary<string, CapturedEnt> Ents);
}
