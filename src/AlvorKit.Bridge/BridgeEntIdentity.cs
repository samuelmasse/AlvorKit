namespace AlvorKit;

/// <summary>Extracts concise human-readable identity labels and kinds from generic ECS component values.</summary>
internal static class BridgeEntIdentity
{
    /// <summary>Shortens backslash- or slash-delimited asset paths to their final readable segment.</summary>
    internal static string ShortenLabel(string raw)
    {
        var trimmed = raw.Trim();

        if (trimmed.Length == 0)
            return trimmed;

        var sep = Math.Max(trimmed.LastIndexOf('\\'), trimmed.LastIndexOf('/'));

        if (sep >= 0 && sep + 1 < trimmed.Length)
            return trimmed[(sep + 1)..];

        return trimmed;
    }

    /// <summary>Derives a clean fallback role kind from bag names when no component supplied a kind.</summary>
    internal static string? InferKindFromBags(string[] bags)
    {
        string? fallback = null;

        for (var i = 0; i < bags.Length; i++)
        {
            var role = TrimBagName(bags[i]);

            if (role is "Object" or "Model" or "Collider" or "Animation" or "Attachment" or "Shield")
            {
                fallback ??= role;
                continue;
            }

            if (role.Length > 0)
                return role;
        }

        return fallback;
    }

    /// <summary>Strips conventional scope prefixes and the Bag suffix from a bag type name.</summary>
    internal static string TrimBagName(string bagName)
    {
        var span = bagName.AsSpan();

        if (span.EndsWith("Bag", StringComparison.Ordinal) && span.Length > 3)
            span = span[..^3];

        if (span.StartsWith("World", StringComparison.Ordinal) && span.Length > 5)
            span = span[5..];

        if (span.StartsWith("Active", StringComparison.Ordinal) && span.Length > 6)
            span = span[6..];

        return span.ToString();
    }

    /// <summary>Infers a coarse display category token from an Ent's kind, bag memberships, and player status.</summary>
    internal static string InferCategory(string? kind, string[] bags, bool isPlayer) =>
        InferCategory(kind ?? InferKindFromBags(bags), isPlayer);

    /// <summary>Infers a coarse display category token from a pre-resolved kind token and player status.</summary>
    internal static string InferCategory(string? token, bool isPlayer)
    {
        if (isPlayer)
            return "player";

        if (string.IsNullOrWhiteSpace(token))
            return "prop";

        if (ContainsAny(token, "Player"))
            return "player";

        if (ContainsAny(token, "Actor", "Biped", "Creature", "Npc", "Character", "Mob", "Unit", "Enemy"))
            return "actor";

        if (ContainsAny(token, "Vehicle", "Ship", "Tank", "Car", "Mount"))
            return "vehicle";

        if (ContainsAny(token, "Weapon", "Projectile", "Item", "Pickup", "Equipment", "Grenade", "Ammo"))
            return "item";

        if (ContainsAny(token, "Machine", "Control", "Device", "Door", "Switch", "Trigger", "Mission", "Difficulty"))
            return "machine";

        if (ContainsAny(token, "Light", "Emitter", "Sound", "Audio", "Fx", "Effect"))
            return "light";

        if (ContainsAny(token, "UI", "Surface", "Widget", "Panel"))
            return "ui";

        return "prop";
    }

    /// <summary>Computes a default relevance priority when no custom describer supplied one.</summary>
    internal static int InferRelevance(string? category, bool isPlayer)
    {
        if (isPlayer)
            return 1000;

        return category switch
        {
            "player" => 1000,
            "enemy" => 850,
            "ally" => 820,
            "actor" => 800,
            "vehicle" => 700,
            "item" => 650,
            "machine" => 500,
            "ui" => 450,
            "light" => 300,
            _ => 100,
        };
    }

    /// <summary>Orders distinct category tokens by descending peak relevance, then ordinal name.</summary>
    internal static string[] OrderCategories(Dictionary<string, int> peakRelevanceByCategory)
    {
        if (peakRelevanceByCategory.Count == 0)
            return [];

        var pairs = new (string Category, int Relevance)[peakRelevanceByCategory.Count];
        var index = 0;

        foreach (var pair in peakRelevanceByCategory)
            pairs[index++] = (pair.Key.ToLowerInvariant(), pair.Value);

        pairs.AsSpan().Sort(static (left, right) =>
        {
            var byRelevance = right.Relevance.CompareTo(left.Relevance);
            return byRelevance != 0 ? byRelevance : StringComparer.Ordinal.Compare(left.Category, right.Category);
        });

        var result = new string[pairs.Length];

        for (var i = 0; i < pairs.Length; i++)
            result[i] = pairs[i].Category;

        return result;
    }

    private static bool ContainsAny(string value, params string[] needles)
    {
        for (var i = 0; i < needles.Length; i++)
        {
            if (value.Contains(needles[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}

/// <summary>Caches per-type property accessors used to derive concise labels and kinds from definition components.</summary>
internal static class BridgeLabelExtractor<T>
{
    private static readonly PropertyInfo? LabelProp = FindStringProperty(typeof(T), "Name", "Tag", "Label", "Title");
    private static readonly PropertyInfo? SecondaryLabelProp = FindStringProperty(typeof(T), "Tag", "Name");
    private static readonly PropertyInfo? KindProp = FindKindProperty(typeof(T));
    private static readonly bool IsInteresting = !typeof(T).IsPrimitive && typeof(T) != typeof(string) &&
        !typeof(T).IsEnum && !typeof(IEnt).IsAssignableFrom(typeof(T)) && !typeof(IEnumerable).IsAssignableFrom(typeof(T)) &&
        (LabelProp != null || KindProp != null);

    /// <summary>Extracts optional kind and label strings from <paramref name="value"/> using cached metadata.</summary>
    internal static bool TryExtract(in T value, out string? kind, out string? label)
    {
        kind = null;
        label = null;

        if (!IsInteresting)
            return false;

        object? boxed = value;

        if (boxed == null)
            return false;

        if (KindProp != null)
            kind = ReadSafeString(KindProp, boxed);

        if (LabelProp != null)
            label = ReadSafeString(LabelProp, boxed);

        if (string.IsNullOrWhiteSpace(label) && SecondaryLabelProp != null && SecondaryLabelProp != LabelProp)
            label = ReadSafeString(SecondaryLabelProp, boxed);

        return !string.IsNullOrWhiteSpace(kind) || !string.IsNullOrWhiteSpace(label);
    }

    private static string? ReadSafeString(PropertyInfo property, object instance)
    {
        try
        {
            var raw = property.GetValue(instance)?.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(raw) ? null : raw;
        }
        catch
        {
            return null;
        }
    }

    private static PropertyInfo? FindStringProperty(Type type, params string[] names)
    {
        foreach (var name in names)
        {
            var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);

            if (prop != null && prop.CanRead && prop.PropertyType == typeof(string) && prop.GetIndexParameters().Length == 0)
                return prop;
        }

        return null;
    }

    private static PropertyInfo? FindKindProperty(Type type)
    {
        var prop = type.GetProperty("Kind", BindingFlags.Public | BindingFlags.Instance);

        if (prop != null && prop.CanRead && prop.GetIndexParameters().Length == 0 &&
            (prop.PropertyType == typeof(string) || prop.PropertyType.IsEnum))
        {
            return prop;
        }

        return null;
    }
}
