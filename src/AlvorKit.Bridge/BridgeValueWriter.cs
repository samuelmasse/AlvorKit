namespace AlvorKit;

/// <summary>Formats typed component values into compact display text and structured JSON with zero boxing on hot types.</summary>
internal static class BridgeValueWriter
{
    /// <summary>Formats <paramref name="value"/> into both a display string and a cloned <see cref="JsonElement"/>.</summary>
    internal static (string Display, JsonElement Json) Format<T>(in T value, long scopeId, BridgeEntTable entTable)
    {
        var buffer = new ArrayBufferWriter<byte>(128);
        string display;

        using (var writer = new Utf8JsonWriter(buffer))
            display = WriteValue(writer, in value, scopeId, entTable);

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return (display, document.RootElement.Clone());
    }

    private static string WriteValue<T>(Utf8JsonWriter writer, in T value, long scopeId, BridgeEntTable entTable)
    {
        if (TryWritePrimitive(writer, in value, out var primitiveDisplay))
            return primitiveDisplay;

        if (BridgeMathsWriter.TryWrite(writer, in value, out var mathsDisplay))
            return mathsDisplay;

        if (BridgeEntReferenceWriter.TryWriteHandle(writer, in value, scopeId, entTable, out var entDisplay))
            return entDisplay;

        if (BridgeEntReferenceWriter.TryWriteArray(writer, in value, scopeId, entTable, out var arrayDisplay))
            return arrayDisplay;

        if (typeof(T).IsEnum)
        {
            var text = value!.ToString() ?? "";
            writer.WriteStringValue(text);
            return text;
        }

        object? boxed = value;

        if (boxed == null)
        {
            writer.WriteNullValue();
            return "null";
        }

        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        BridgeObjectWriter.WriteObject(writer, boxed, scopeId, entTable, 0, visited);
        return BridgeObjectWriter.BuildDisplay(boxed, typeof(T));
    }

    private static bool TryWritePrimitive<T>(Utf8JsonWriter writer, in T value, out string display)
    {
        if (typeof(T) == typeof(bool))
        {
            var v = Unsafe.As<T, bool>(ref Unsafe.AsRef(in value));
            writer.WriteBooleanValue(v);
            display = v ? "true" : "false";
            return true;
        }

        if (typeof(T) == typeof(int))
        {
            var v = Unsafe.As<T, int>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(long))
        {
            var v = Unsafe.As<T, long>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(float))
        {
            var v = Unsafe.As<T, float>(ref Unsafe.AsRef(in value));
            BridgeObjectWriter.WriteFloat(writer, v);
            display = v.ToString("G6", CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(double))
        {
            var v = Unsafe.As<T, double>(ref Unsafe.AsRef(in value));
            BridgeObjectWriter.WriteDouble(writer, v);
            display = v.ToString("G9", CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(string))
        {
            var v = Unsafe.As<T, string?>(ref Unsafe.AsRef(in value));

            if (v == null)
            {
                writer.WriteNullValue();
                display = "null";
            }
            else
            {
                writer.WriteStringValue(v);
                display = BridgeObjectWriter.TruncateDisplay(v);
            }

            return true;
        }

        if (typeof(T) == typeof(Guid))
        {
            var v = Unsafe.As<T, Guid>(ref Unsafe.AsRef(in value));
            display = v.ToString();
            writer.WriteStringValue(display);
            return true;
        }

        return TryWriteExtendedNumeric(writer, in value, out display);
    }

    private static bool TryWriteExtendedNumeric<T>(Utf8JsonWriter writer, in T value, out string display)
    {
        if (typeof(T) == typeof(byte))
        {
            var v = Unsafe.As<T, byte>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(sbyte))
        {
            var v = Unsafe.As<T, sbyte>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(short))
        {
            var v = Unsafe.As<T, short>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(ushort))
        {
            var v = Unsafe.As<T, ushort>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(uint))
        {
            var v = Unsafe.As<T, uint>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(ulong))
        {
            var v = Unsafe.As<T, ulong>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        if (typeof(T) == typeof(decimal))
        {
            var v = Unsafe.As<T, decimal>(ref Unsafe.AsRef(in value));
            writer.WriteNumberValue(v);
            display = v.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        display = "";
        return false;
    }
}
