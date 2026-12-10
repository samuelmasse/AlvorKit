namespace AlvorKit;

/// <summary>Maps live Ents to Bridge-owned opaque string identifiers per scope without exposing internal ECS slots.</summary>
internal class BridgeEntTable
{
    private const string IdPrefix = "ent-";

    private readonly object sync = new();
    private readonly Dictionary<long, BridgeEntScopeBucket> scopes = [];

    /// <summary>Returns the stable Bridge identifier for <paramref name="ent"/> within <paramref name="scopeId"/>.</summary>
    internal string GetOrAssignId(long scopeId, Ent ent) => GetOrAssignId(scopeId, ent, null, null, null, null);

    /// <summary>Returns the stable Bridge identifier for <paramref name="ent"/> and updates its cached arena and label metadata.</summary>
    internal string GetOrAssignId(
        long scopeId,
        Ent ent,
        string? arenaName,
        string? arenaType,
        string? label,
        string? kind)
    {
        lock (sync)
        {
            if (!scopes.TryGetValue(scopeId, out var bucket))
            {
                bucket = new();
                scopes[scopeId] = bucket;
            }

            if (bucket.ByEnt.TryGetValue(ent, out var existing))
            {
                var current = bucket.ById[existing];
                var nextArenaName = arenaName ?? current.ArenaName;
                var nextArenaType = arenaType ?? current.ArenaType;
                var nextLabel = label ?? current.Label;
                var nextKind = kind ?? current.Kind;
                var sameArenaName = string.Equals(nextArenaName, current.ArenaName, StringComparison.Ordinal);
                var sameArenaType = string.Equals(nextArenaType, current.ArenaType, StringComparison.Ordinal);
                var sameLabel = string.Equals(nextLabel, current.Label, StringComparison.Ordinal);
                var sameKind = string.Equals(nextKind, current.Kind, StringComparison.Ordinal);

                if (sameArenaName && sameArenaType && sameLabel && sameKind)
                    return current.Id;

                bucket.ById[existing] = new(ent, current.Id, nextArenaName, nextArenaType, nextLabel, nextKind);
                return current.Id;
            }

            var next = ++bucket.NextId;
            var formatted = FormatId(next);
            bucket.ByEnt[ent] = next;
            bucket.ById[next] = new(ent, formatted, arenaName, arenaType, label, kind);
            return formatted;
        }
    }

    /// <summary>Looks up an already-assigned Bridge identifier without mutating the table or allocating.</summary>
    internal bool TryGetId(long scopeId, Ent ent, out string id)
    {
        lock (sync)
        {
            if (scopes.TryGetValue(scopeId, out var bucket) && bucket.ByEnt.TryGetValue(ent, out var existing))
            {
                id = bucket.ById[existing].Id;
                return true;
            }
        }

        id = "";
        return false;
    }

    /// <summary>Gets cached display identity for <paramref name="ent"/> when already observed in <paramref name="scopeId"/>.</summary>
    internal (string? Label, string? Kind) GetCachedIdentity(long scopeId, Ent ent)
    {
        lock (sync)
        {
            if (scopes.TryGetValue(scopeId, out var bucket) && bucket.ByEnt.TryGetValue(ent, out var id))
            {
                var rec = bucket.ById[id];
                return (rec.Label, rec.Kind);
            }

            return (null, null);
        }
    }

    /// <summary>Resolves an opaque Bridge Ent identifier within <paramref name="scopeId"/> when the Ent is still alive.</summary>
    internal bool TryResolve(long scopeId, string rawId, out BridgeEntRecord record)
    {
        record = null!;

        if (!TryParseNumericId(rawId, out var numericId))
            return false;

        lock (sync)
        {
            if (!scopes.TryGetValue(scopeId, out var bucket) || !bucket.ById.TryGetValue(numericId, out var entry))
                return false;

            if (!entry.Ent.IsAlive)
            {
                bucket.ById.Remove(numericId);
                bucket.ByEnt.Remove(entry.Ent);
                return false;
            }

            record = entry;
            return true;
        }
    }

    /// <summary>Removes disposed Ent entries from a scope bucket when stale entries exceed twice the live count.</summary>
    internal void PruneDead(long scopeId, int liveCount)
    {
        lock (sync)
        {
            if (!scopes.TryGetValue(scopeId, out var bucket) || bucket.ById.Count <= liveCount * 2 + 32)
                return;

            List<long> stale = [];

            foreach (var pair in bucket.ById)
            {
                if (!pair.Value.Ent.IsAlive)
                    stale.Add(pair.Key);
            }

            foreach (var id in stale)
            {
                if (bucket.ById.Remove(id, out var dead))
                    bucket.ByEnt.Remove(dead.Ent);
            }
        }
    }

    /// <summary>Drops all cached Ent identifiers for an ended scope.</summary>
    internal void RemoveScope(long scopeId)
    {
        lock (sync)
            scopes.Remove(scopeId);
    }

    private static string FormatId(long id) => $"{IdPrefix}{id}";

    private static bool TryParseNumericId(string rawId, out long id)
    {
        var span = rawId.AsSpan();

        if (span.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase))
            span = span[IdPrefix.Length..];

        return long.TryParse(span, out id) && id > 0;
    }
}
