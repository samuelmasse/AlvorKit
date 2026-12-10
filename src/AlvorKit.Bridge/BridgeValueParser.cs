namespace AlvorKit;

/// <summary>Parses JSON values into primitives, enums, strings, nullable wrappers, and AlvorKit maths structs.</summary>
public static class BridgeValueParser
{
    /// <summary>Returns whether <paramref name="type"/> is directly editable by the built-in parser.</summary>
    public static bool IsBuiltInEditable(Type type)
    {
        var inner = Nullable.GetUnderlyingType(type) ?? type;
        return inner == typeof(bool) || inner == typeof(byte) || inner == typeof(sbyte) ||
            inner == typeof(short) || inner == typeof(ushort) || inner == typeof(int) || inner == typeof(uint) ||
            inner == typeof(long) || inner == typeof(ulong) || inner == typeof(float) || inner == typeof(double) ||
            inner == typeof(decimal) || inner == typeof(string) || inner.IsEnum ||
            BridgeMathsValueParser.IsMathsType(inner);
    }

    /// <summary>Returns the declared enum member names for <paramref name="type"/> (unwrapping nullable), or null.</summary>
    public static string[]? GetEnumNames(Type type)
    {
        var inner = Nullable.GetUnderlyingType(type) ?? type;
        return inner.IsEnum ? Enum.GetNames(inner) : null;
    }

    /// <summary>Attempts to parse <paramref name="json"/> into a value of <paramref name="targetType"/>.</summary>
    public static bool TryParseBuiltIn(Type targetType, JsonElement json, out object? value, out string? error)
    {
        var nullableInner = Nullable.GetUnderlyingType(targetType);

        if (json.ValueKind == JsonValueKind.Null)
        {
            if (nullableInner != null || !targetType.IsValueType)
            {
                value = null;
                error = null;
                return true;
            }

            value = null;
            error = $"Type '{targetType.Name}' cannot be null.";
            return false;
        }

        var inner = nullableInner ?? targetType;

        if (TryParseScalar(inner, json, out value, out error))
            return true;

        if (error != null)
            return false;

        if (BridgeMathsValueParser.TryParse(inner, json, out value, out error))
            return true;

        error ??= $"Type '{targetType.Name}' is not editable.";
        return false;
    }

    private static bool TryParseScalar(Type type, JsonElement json, out object? value, out string? error)
    {
        error = null;
        value = null;

        if (type == typeof(bool))
        {
            if (json.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                value = json.GetBoolean();
                return true;
            }

            error = "Expected boolean.";
            return false;
        }

        if (type == typeof(string))
        {
            if (json.ValueKind == JsonValueKind.String)
            {
                value = json.GetString() ?? "";
                return true;
            }

            error = "Expected string.";
            return false;
        }

        if (type.IsEnum)
            return TryParseEnum(type, json, out value, out error);

        if (type == typeof(int))
            return TryNum(json, static j => j.TryGetInt32(out var r) ? (true, r) : (false, 0), out value, out error);
        if (type == typeof(uint))
            return TryNum(json, static j => j.TryGetUInt32(out var r) ? (true, r) : (false, 0u), out value, out error);
        if (type == typeof(long))
            return TryNum(json, static j => j.TryGetInt64(out var r) ? (true, r) : (false, 0L), out value, out error);
        if (type == typeof(ulong))
            return TryNum(json, static j => j.TryGetUInt64(out var r) ? (true, r) : (false, 0UL), out value, out error);
        if (type == typeof(short))
            return TryNum(json, static j => j.TryGetInt16(out var r) ? (true, r) : (false, (short)0), out value, out error);
        if (type == typeof(ushort))
            return TryNum(json, static j => j.TryGetUInt16(out var r) ? (true, r) : (false, (ushort)0), out value, out error);
        if (type == typeof(byte))
            return TryNum(json, static j => j.TryGetByte(out var r) ? (true, r) : (false, (byte)0), out value, out error);
        if (type == typeof(sbyte))
            return TryNum(json, static j => j.TryGetSByte(out var r) ? (true, r) : (false, (sbyte)0), out value, out error);
        if (type == typeof(float))
            return TryNum(json, static j => j.TryGetSingle(out var r) ? (true, r) : (false, 0f), out value, out error);
        if (type == typeof(double))
            return TryNum(json, static j => j.TryGetDouble(out var r) ? (true, r) : (false, 0d), out value, out error);
        if (type == typeof(decimal))
            return TryNum(json, static j => j.TryGetDecimal(out var r) ? (true, r) : (false, 0m), out value, out error);

        return false;
    }

    private static bool TryParseEnum(Type type, JsonElement json, out object? value, out string? error)
    {
        value = null;
        error = null;

        if (json.ValueKind == JsonValueKind.String && Enum.TryParse(type, json.GetString(), true, out var named))
        {
            value = named;
            return true;
        }

        if (json.ValueKind == JsonValueKind.Number && json.TryGetInt64(out var raw))
        {
            value = Enum.ToObject(type, raw);
            return true;
        }

        error = $"Expected enum value for '{type.Name}'.";
        return false;
    }

    private static bool TryNum<T>(
        JsonElement json,
        Func<JsonElement, (bool Ok, T Val)> parse,
        out object? value,
        out string? error)
    {
        if (json.ValueKind == JsonValueKind.Number)
        {
            var (ok, parsed) = parse(json);

            if (ok)
            {
                value = parsed;
                error = null;
                return true;
            }
        }

        value = null;
        error = $"Expected {typeof(T).Name}.";
        return false;
    }
}
