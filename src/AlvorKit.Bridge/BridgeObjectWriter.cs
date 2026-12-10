namespace AlvorKit;

/// <summary>Serializes arbitrary game structs, classes, and collections into bounded-depth JSON for single-Ent inspection.</summary>
internal static class BridgeObjectWriter
{
    private const int MaxDepth = 2;
    private const int MaxMembers = 20;
    private const int MaxItems = 12;

    private static readonly ConcurrentDictionary<Type, CachedMembers> MemberCache = [];

    /// <summary>Writes a boxed complex value into <paramref name="writer"/> with depth, item, and cycle limits.</summary>
    internal static void WriteObject(
        Utf8JsonWriter writer,
        object? value,
        long scopeId,
        BridgeEntTable entTable,
        int depth,
        HashSet<object> visited)
    {
        if (value == null)
        {
            writer.WriteNullValue();
            return;
        }

        if (BridgeScalarObjectWriter.TryWrite(writer, value, scopeId, entTable))
            return;

        var type = value.GetType();

        if (depth >= MaxDepth)
        {
            writer.WriteStringValue(BridgeScalarObjectWriter.BuildDisplay(value, type));
            return;
        }

        var tracked = !type.IsValueType;

        if (tracked && !visited.Add(value))
        {
            writer.WriteStringValue("<cycle>");
            return;
        }

        try
        {
            if (value is IEnumerable sequence)
                WriteSequence(writer, sequence, type, scopeId, entTable, depth, visited);
            else WriteStructuredObject(writer, value, type, scopeId, entTable, depth, visited);
        }
        finally
        {
            if (tracked)
                visited.Remove(value);
        }
    }

    /// <summary>Produces a concise single-line display summary for a complex component value.</summary>
    internal static string BuildDisplay(object? value, Type type) => BridgeScalarObjectWriter.BuildDisplay(value, type);

    /// <summary>Truncates long display strings to keep inspection tables compact.</summary>
    internal static string TruncateDisplay(string text) => BridgeScalarObjectWriter.TruncateDisplay(text);

    /// <summary>Writes a float as a JSON number when finite or as an invariant string for NaN and infinity.</summary>
    internal static void WriteFloat(Utf8JsonWriter writer, float value)
    {
        if (float.IsFinite(value))
            writer.WriteNumberValue(value);
        else writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Writes a double as a JSON number when finite or as an invariant string for NaN and infinity.</summary>
    internal static void WriteDouble(Utf8JsonWriter writer, double value)
    {
        if (double.IsFinite(value))
            writer.WriteNumberValue(value);
        else writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }

    private static void WriteSequence(
        Utf8JsonWriter writer,
        IEnumerable sequence,
        Type type,
        long scopeId,
        BridgeEntTable entTable,
        int depth,
        HashSet<object> visited)
    {
        if (depth >= 1 && sequence is ICollection nested && nested.Count > 4)
        {
            writer.WriteStringValue($"{BridgeScalarObjectWriter.FormatCollectionType(type)}[{nested.Count}]");
            return;
        }

        writer.WriteStartArray();
        var count = 0;

        foreach (var item in sequence)
        {
            if (count >= MaxItems)
            {
                writer.WriteStringValue("...");
                break;
            }

            WriteObject(writer, item, scopeId, entTable, depth + 1, visited);
            count++;
        }

        writer.WriteEndArray();
    }

    private static void WriteStructuredObject(
        Utf8JsonWriter writer,
        object value,
        Type type,
        long scopeId,
        BridgeEntTable entTable,
        int depth,
        HashSet<object> visited)
    {
        var members = MemberCache.GetOrAdd(type, BuildMemberCache);

        if (members.Fields.Length == 0 && members.Properties.Length == 0)
        {
            writer.WriteStringValue(TruncateDisplay(BridgeScalarObjectWriter.SafeToString(value, type)));
            return;
        }

        var wrote = 0;
        writer.WriteStartObject();

        foreach (var field in members.Fields)
        {
            if (wrote >= MaxMembers)
                break;

            writer.WritePropertyName(field.Name);
            WriteObject(writer, field.GetValue(value), scopeId, entTable, depth + 1, visited);
            wrote++;
        }

        foreach (var property in members.Properties)
        {
            if (wrote >= MaxMembers)
                break;

            object? memberValue;

            try
            {
                memberValue = property.GetValue(value);
            }
            catch
            {
                continue;
            }

            writer.WritePropertyName(property.Name);
            WriteObject(writer, memberValue, scopeId, entTable, depth + 1, visited);
            wrote++;
        }

        writer.WriteEndObject();
    }

    private static CachedMembers BuildMemberCache(Type type)
    {
        var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
        var rawProps = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        List<PropertyInfo> readable = [];

        foreach (var prop in rawProps)
        {
            if (prop.CanRead && prop.GetIndexParameters().Length == 0)
                readable.Add(prop);
        }

        return new(fields, [.. readable]);
    }

    private readonly record struct CachedMembers(FieldInfo[] Fields, PropertyInfo[] Properties);
}
