namespace AlvorKit;

/// <summary>Converts strings and TOML model values to and from supported configuration property types.</summary>
internal static class ConfigValueParser
{
    /// <summary>Attempts to parse a CLI or environment string into <paramref name="targetType"/>.</summary>
    internal static bool TryParseString(string raw, Type targetType, out object? value, out string? error)
    {
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        value = null;
        error = null;

        if (underlying == typeof(string))
        {
            value = raw;
            return true;
        }

        if (underlying == typeof(bool))
        {
            if (TryParseBool(raw, out var parsedBool))
            {
                value = parsedBool;
                return true;
            }

            error = $"invalid boolean '{raw}' (expected true/false or 1/0)";
            return false;
        }

        if (underlying == typeof(int))
        {
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedInt))
            {
                value = parsedInt;
                return true;
            }

            error = $"invalid 32-bit integer '{raw}'";
            return false;
        }

        if (underlying == typeof(long))
        {
            if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLong))
            {
                value = parsedLong;
                return true;
            }

            error = $"invalid 64-bit integer '{raw}'";
            return false;
        }

        if (underlying == typeof(float))
        {
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedFloat)
                && float.IsFinite(parsedFloat))
            {
                value = parsedFloat;
                return true;
            }

            error = $"invalid float '{raw}'";
            return false;
        }

        if (underlying == typeof(double))
        {
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedDouble)
                && double.IsFinite(parsedDouble))
            {
                value = parsedDouble;
                return true;
            }

            error = $"invalid double '{raw}'";
            return false;
        }

        if (underlying.IsEnum)
        {
            if (Enum.TryParse(underlying, raw, true, out var parsedEnum) && Enum.IsDefined(underlying, parsedEnum))
            {
                value = parsedEnum;
                return true;
            }

            var valid = string.Join(", ", Enum.GetNames(underlying));
            error = $"invalid {underlying.Name} '{raw}' (valid values: {valid})";
            return false;
        }

        if (IsStringSequence(targetType))
        {
            string[] items = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            value = items;
            return true;
        }

        error = $"unsupported config property type '{targetType.Name}'";
        return false;
    }

    /// <summary>Attempts to convert a parsed Tomlyn object into <paramref name="targetType"/>.</summary>
    internal static bool TryConvertTomlValue(object raw, Type targetType, out object? value, out string? error)
    {
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        value = null;
        error = null;

        if (underlying == typeof(string))
        {
            if (raw is string text)
            {
                value = text;
                return true;
            }

            error = $"expected string, got {raw.GetType().Name}";
            return false;
        }

        if (underlying == typeof(bool))
        {
            if (raw is bool b)
            {
                value = b;
                return true;
            }

            error = $"expected boolean, got {raw.GetType().Name}";
            return false;
        }

        if (underlying == typeof(int))
        {
            if (raw is long i64 && i64 >= int.MinValue && i64 <= int.MaxValue)
            {
                value = (int)i64;
                return true;
            }

            if (raw is int i32)
            {
                value = i32;
                return true;
            }

            error = $"expected integer, got {raw.GetType().Name}";
            return false;
        }

        if (underlying == typeof(long))
        {
            if (raw is long i64)
            {
                value = i64;
                return true;
            }

            if (raw is int i32)
            {
                value = (long)i32;
                return true;
            }

            error = $"expected integer, got {raw.GetType().Name}";
            return false;
        }

        if (underlying == typeof(float))
        {
            if (raw is double d && double.IsFinite(d))
            {
                value = (float)d;
                return true;
            }

            if (raw is long i64)
            {
                value = (float)i64;
                return true;
            }

            error = $"expected number, got {raw.GetType().Name}";
            return false;
        }

        if (underlying == typeof(double))
        {
            if (raw is double d && double.IsFinite(d))
            {
                value = d;
                return true;
            }

            if (raw is long i64)
            {
                value = (double)i64;
                return true;
            }

            error = $"expected number, got {raw.GetType().Name}";
            return false;
        }

        if (underlying.IsEnum)
        {
            if (raw is string text)
                return TryParseString(text, targetType, out value, out error);

            error = $"expected enum string for {underlying.Name}, got {raw.GetType().Name}";
            return false;
        }

        if (IsStringSequence(targetType))
        {
            if (raw is TomlArray array)
            {
                var items = new string[array.Count];

                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is not string item)
                    {
                        error = $"expected string element at index {i}";
                        return false;
                    }

                    items[i] = item;
                }

                value = items;
                return true;
            }

            error = $"expected string array, got {raw.GetType().Name}";
            return false;
        }

        error = $"unsupported config property type '{targetType.Name}'";
        return false;
    }

    /// <summary>Returns true when <paramref name="type"/> is <c>string[]</c> or <c>IReadOnlyList&lt;string&gt;</c>.</summary>
    internal static bool IsStringSequence(Type type) =>
        type == typeof(string[]) || type == typeof(IReadOnlyList<string>);

    /// <summary>Formats a resolved configuration value for display in provenance logs or dumps.</summary>
    internal static string FormatDisplay(object? value, bool isSecret)
    {
        if (value == null)
            return "<unset>";

        if (isSecret)
            return "<redacted>";

        if (value is string[] arr)
            return "[" + string.Join(", ", arr.Select(QuoteToml)) + "]";

        if (value is IReadOnlyList<string> list)
            return "[" + string.Join(", ", list.Select(QuoteToml)) + "]";

        if (value is string text)
            return QuoteToml(text);

        if (value is bool b)
            return b ? "true" : "false";

        if (value is float f)
            return f.ToString("0.######", CultureInfo.InvariantCulture);

        if (value is double d)
            return d.ToString("0.######", CultureInfo.InvariantCulture);

        if (value is IFormattable formattable)
            return formattable.ToString(null, CultureInfo.InvariantCulture);

        return value.ToString() ?? string.Empty;
    }

    /// <summary>Formats a value as a TOML literal.</summary>
    internal static string FormatTomlLiteral(object? value)
    {
        if (value == null)
            return "\"\"";

        if (value is bool b)
            return b ? "true" : "false";

        if (value is string text)
            return QuoteToml(text);

        if (value is Enum e)
            return QuoteToml(e.ToString());

        if (value is int or long)
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";

        if (value is float f)
            return FormatFloatToml(f);

        if (value is double d)
            return FormatDoubleToml(d);

        if (value is IEnumerable<string> items)
            return "[" + string.Join(", ", items.Select(QuoteToml)) + "]";

        return QuoteToml(value.ToString() ?? string.Empty);
    }

    /// <summary>Quotes and escapes a TOML basic string literal.</summary>
    internal static string QuoteToml(string value)
    {
        var escaped = value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }

    private static string FormatFloatToml(float value)
    {
        var text = value.ToString("0.######", CultureInfo.InvariantCulture);
        return text.Contains('.') ? text : text + ".0";
    }

    private static string FormatDoubleToml(double value)
    {
        var text = value.ToString("0.######", CultureInfo.InvariantCulture);
        return text.Contains('.') ? text : text + ".0";
    }

    private static bool TryParseBool(string raw, out bool result)
    {
        if (bool.TryParse(raw, out result))
            return true;

        if (raw is "1" or "yes" or "YES" or "Yes" or "on" or "ON" or "On")
        {
            result = true;
            return true;
        }

        if (raw is "0" or "no" or "NO" or "No" or "off" or "OFF" or "Off")
        {
            result = false;
            return true;
        }

        result = false;
        return false;
    }
}
