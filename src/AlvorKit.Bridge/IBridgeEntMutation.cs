namespace AlvorKit;

/// <summary>Optional dev-only JSON parser for engine or game component wrapper types such as <c>UiProp&lt;T&gt;</c>.</summary>
public interface IBridgeValueParser
{
    /// <summary>Returns whether this parser can deserialize JSON into <paramref name="targetType"/>.</summary>
    bool CanParse(Type targetType);

    /// <summary>Returns enum member names for <paramref name="targetType"/> when it wraps an enum, or null.</summary>
    string[]? GetEnumNames(Type targetType);

    /// <summary>Attempts to parse <paramref name="json"/> into an instance assignable to <paramref name="targetType"/>.</summary>
    bool TryParse(Type targetType, JsonElement json, out object? value, out string? error);
}

/// <summary>Optional dev-only callback invoked after a live component mutation so games can refresh derived indices.</summary>
public interface IBridgeEntMutationHook
{
    /// <summary>Called on the frame thread after <paramref name="componentName"/> changed on <paramref name="ent"/>.</summary>
    void OnEntMutated(InjectorScope scope, Ent ent, string componentName);
}
