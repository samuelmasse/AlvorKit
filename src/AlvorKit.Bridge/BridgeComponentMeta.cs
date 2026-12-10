namespace AlvorKit;

/// <summary>Formats stable display names for ECS component markers without repeated reflection.</summary>
internal static class BridgeComponentMeta
{
    /// <summary>Trims the conventional Components suffix from a generated component group name.</summary>
    internal static string TrimGroupSuffix(string groupName) =>
        groupName.EndsWith("Components", StringComparison.Ordinal) && groupName.Length > "Components".Length
            ? groupName[..^"Components".Length]
            : groupName;

    /// <summary>Strips generic arity suffixes from a CLR type name.</summary>
    internal static string ShortTypeName(Type type)
    {
        var name = type.Name;
        var tick = name.IndexOf('`');
        return tick >= 0 ? name[..tick] : name;
    }
}

/// <summary>Caches sparse component naming metadata once per closed marker type <typeparamref name="N"/>.</summary>
internal static class BridgeComponentMeta<N>
{
    /// <summary>Gets the short CLR marker name.</summary>
    internal static readonly string ShortName = BridgeComponentMeta.ShortTypeName(typeof(N));

    /// <summary>Gets the declaring component group type name when nested inside a component group, or null.</summary>
    internal static readonly string? GroupName = typeof(N).DeclaringType != null
        ? BridgeComponentMeta.ShortTypeName(typeof(N).DeclaringType!)
        : null;

    /// <summary>Gets the concise display name shown in UI tables and agent JSON.</summary>
    internal static readonly string DisplayName = GroupName != null
        ? $"{BridgeComponentMeta.TrimGroupSuffix(GroupName)}.{ShortName}"
        : ShortName;
}

/// <summary>Caches archetypal component naming metadata once per closed marker and group pair.</summary>
internal static class BridgeComponentMeta<N, A>
{
    /// <summary>Gets the archetypal group type name.</summary>
    internal static readonly string GroupName = BridgeComponentMeta.ShortTypeName(typeof(A));

    /// <summary>Gets the concise group-qualified display name shown in UI tables and agent JSON.</summary>
    internal static readonly string DisplayName =
        $"{BridgeComponentMeta.TrimGroupSuffix(GroupName)}.{BridgeComponentMeta<N>.ShortName}";
}
