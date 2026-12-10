namespace AlvorKit;

/// <summary>Writes boxed scalar, enum, delegate, and display strings for nested object inspection.</summary>
internal static class BridgeScalarObjectWriter
{
    private const int MaxDisplayChars = 120;

    /// <summary>Attempts to write a boxed primitive, enum, Ent handle, math primitive, or delegate value.</summary>
    internal static bool TryWrite(Utf8JsonWriter writer, object value, long scopeId, BridgeEntTable entTable)
    {
        if (BridgeMathsWriter.TryWriteBoxed(writer, value))
            return true;

        switch (value)
        {
            case string text: writer.WriteStringValue(text); return true;
            case bool flag: writer.WriteBooleanValue(flag); return true;
            case byte u8: writer.WriteNumberValue(u8); return true;
            case sbyte i8: writer.WriteNumberValue(i8); return true;
            case short i16: writer.WriteNumberValue(i16); return true;
            case ushort u16: writer.WriteNumberValue(u16); return true;
            case int i32: writer.WriteNumberValue(i32); return true;
            case uint u32: writer.WriteNumberValue(u32); return true;
            case long i64: writer.WriteNumberValue(i64); return true;
            case ulong u64: writer.WriteNumberValue(u64); return true;
            case float f32: BridgeObjectWriter.WriteFloat(writer, f32); return true;
            case double f64: BridgeObjectWriter.WriteDouble(writer, f64); return true;
            case decimal dec: writer.WriteNumberValue(dec); return true;
            case char ch: writer.WriteStringValue(ch.ToString()); return true;
            case Guid guid: writer.WriteStringValue(guid.ToString()); return true;
            case Enum enumValue: writer.WriteStringValue(enumValue.ToString()); return true;
            case IEnt entValue: BridgeEntReferenceWriter.WriteBoxedEnt(writer, entValue, scopeId, entTable); return true;
            case EntHandle handle: BridgeEntReferenceWriter.WriteHandleOnly(writer, handle); return true;
            case Delegate callback: writer.WriteStringValue(FormatDelegate(callback)); return true;
            default: return false;
        }
    }

    /// <summary>Produces a concise single-line display summary for a complex component value.</summary>
    internal static string BuildDisplay(object? value, Type type)
    {
        if (value == null)
            return "null";

        if (value is string text)
            return TruncateDisplay(text);

        if (value is Delegate callback)
            return FormatDelegate(callback);

        if (value is ICollection collection)
            return $"{FormatCollectionType(type)}[{collection.Count}]";

        if (TryBuildNamedSummary(value, type, out var named))
            return named;

        return TruncateDisplay(SafeToString(value, type));
    }

    /// <summary>Truncates long display strings to keep inspection tables compact.</summary>
    internal static string TruncateDisplay(string text) =>
        text.Length <= MaxDisplayChars ? text : string.Concat(text.AsSpan(0, MaxDisplayChars - 3), "...");

    /// <summary>Formats a collection or array element type name concisely.</summary>
    internal static string FormatCollectionType(Type type) =>
        type.IsArray ? BridgeComponentMeta.ShortTypeName(type.GetElementType()!) : BridgeComponentMeta.ShortTypeName(type);

    /// <summary>Safely calls <c>ToString()</c> with a type-name fallback on failure.</summary>
    internal static string SafeToString(object value, Type type)
    {
        try
        {
            return value.ToString() ?? BridgeComponentMeta.ShortTypeName(type);
        }
        catch
        {
            return BridgeComponentMeta.ShortTypeName(type);
        }
    }

    private static bool TryBuildNamedSummary(object value, Type type, out string summary)
    {
        var tag = ReadStringProp(type, value, "Tag") ?? ReadStringProp(type, value, "Name");
        var kind = ReadStringProp(type, value, "Kind");

        if (tag != null && kind != null)
        {
            summary = $"{kind} · {BridgeEntIdentity.ShortenLabel(tag)}";
            return true;
        }

        if (tag != null)
        {
            summary = BridgeEntIdentity.ShortenLabel(tag);
            return true;
        }

        summary = "";
        return false;
    }

    private static string? ReadStringProp(Type type, object value, string name)
    {
        var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);

        if (prop == null || !prop.CanRead || prop.GetIndexParameters().Length != 0)
            return null;

        if (prop.PropertyType != typeof(string) && !prop.PropertyType.IsEnum)
            return null;

        try
        {
            var text = prop.GetValue(value)?.ToString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch
        {
            return null;
        }
    }

    private static string FormatDelegate(Delegate callback)
    {
        var method = callback.Method;
        var owner = method.DeclaringType != null ? BridgeComponentMeta.ShortTypeName(method.DeclaringType) : "";
        return owner.Length > 0 ? $"{owner}.{method.Name}()" : $"{method.Name}()";
    }
}
