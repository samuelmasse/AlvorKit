namespace AlvorKit;

/// <summary>Formats Ent handles and Ent arrays into structured link objects without boxing value handles.</summary>
internal static class BridgeEntReferenceWriter
{
    private const int MaxEntArrayItems = 32;

    /// <summary>Extracts a read-only <see cref="Ent"/> handle from a generic component value without boxing.</summary>
    internal static bool TryReadEnt<T>(in T value, out Ent ent)
    {
        if (typeof(T) == typeof(Ent))
        {
            ent = Unsafe.As<T, Ent>(ref Unsafe.AsRef(in value));
            return true;
        }

        if (typeof(T) == typeof(EntMut))
        {
            ent = Unsafe.As<T, EntMut>(ref Unsafe.AsRef(in value));
            return true;
        }

        if (typeof(T) == typeof(EntPtr))
        {
            ent = Unsafe.As<T, EntPtr>(ref Unsafe.AsRef(in value));
            return true;
        }

        if (typeof(T) == typeof(EntMutIdx))
        {
            ent = Unsafe.As<T, EntMutIdx>(ref Unsafe.AsRef(in value));
            return true;
        }

        if (typeof(T) == typeof(EntPtrIdx))
        {
            ent = Unsafe.As<T, EntPtrIdx>(ref Unsafe.AsRef(in value));
            return true;
        }

        ent = default;
        return false;
    }

    /// <summary>Attempts to write a single Ent handle value without boxing.</summary>
    internal static bool TryWriteHandle<T>(
        Utf8JsonWriter writer,
        in T value,
        long scopeId,
        BridgeEntTable entTable,
        out string display)
    {
        if (TryReadEnt(in value, out var ent))
        {
            WriteEntObject(writer, ent, scopeId, entTable);
            display = ent.IsAlive ? entTable.GetOrAssignId(scopeId, ent) : ent.ToString();
            return true;
        }

        if (typeof(T) == typeof(EntHandle))
        {
            var handle = Unsafe.As<T, EntHandle>(ref Unsafe.AsRef(in value));
            WriteHandleOnly(writer, handle);
            display = handle.ToString();
            return true;
        }

        display = "";
        return false;
    }

    /// <summary>Attempts to write an array of Ent handles without boxing elements.</summary>
    internal static bool TryWriteArray<T>(
        Utf8JsonWriter writer,
        in T value,
        long scopeId,
        BridgeEntTable entTable,
        out string display)
    {
        if (typeof(T) == typeof(Ent[]))
        {
            var items = Unsafe.As<T, Ent[]?>(ref Unsafe.AsRef(in value));
            display = WriteArrayCore(writer, items, static e => e, scopeId, entTable);
            return true;
        }

        if (typeof(T) == typeof(EntMutIdx[]))
        {
            var items = Unsafe.As<T, EntMutIdx[]?>(ref Unsafe.AsRef(in value));
            display = WriteArrayCore(writer, items, static e => e, scopeId, entTable);
            return true;
        }

        if (typeof(T) == typeof(EntMut[]))
        {
            var items = Unsafe.As<T, EntMut[]?>(ref Unsafe.AsRef(in value));
            display = WriteArrayCore(writer, items, static e => e, scopeId, entTable);
            return true;
        }

        display = "";
        return false;
    }

    /// <summary>Writes a structured link object representing an Ent handle.</summary>
    internal static void WriteEntObject(Utf8JsonWriter writer, Ent ent, long scopeId, BridgeEntTable entTable)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", "ent");

        if (ent.IsAlive)
        {
            var (label, entKind) = entTable.GetCachedIdentity(scopeId, ent);

            if (label == null && entKind == null)
            {
                var probe = new BridgeEntSummaryVisitor();
                ent.Visit(probe);
                label = probe.Label;
                entKind = probe.Kind;
            }

            var id = entTable.GetOrAssignId(scopeId, ent, null, null, label, entKind);
            writer.WriteString("id", id);
            writer.WriteString("label", label);
            writer.WriteString("entKind", entKind);
            writer.WriteBoolean("alive", true);
            writer.WriteString("summary", ent.ToString());
        }
        else
        {
            writer.WriteNull("id");
            writer.WriteNull("label");
            writer.WriteNull("entKind");
            writer.WriteBoolean("alive", false);
            writer.WriteString("summary", ent.ToString());
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes a boxed <see cref="IEnt"/> reference discovered inside a nested object or collection.</summary>
    internal static void WriteBoxedEnt(Utf8JsonWriter writer, IEnt value, long scopeId, BridgeEntTable entTable)
    {
        var ent = value switch
        {
            Ent read => read,
            EntMut mut => (Ent)mut,
            EntPtr ptr => (Ent)ptr,
            EntMutIdx mutIdx => (Ent)mutIdx,
            EntPtrIdx ptrIdx => (Ent)ptrIdx,
            _ => default,
        };

        WriteEntObject(writer, ent, scopeId, entTable);
    }

    /// <summary>Writes a summary object for a standalone <see cref="EntHandle"/> value.</summary>
    internal static void WriteHandleOnly(Utf8JsonWriter writer, EntHandle handle)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", "entHandle");
        writer.WriteString("summary", handle.ToString());
        writer.WriteEndObject();
    }

    private static string WriteArrayCore<TItem>(
        Utf8JsonWriter writer,
        TItem[]? items,
        Func<TItem, Ent> project,
        long scopeId,
        BridgeEntTable entTable)
    {
        if (items == null)
        {
            writer.WriteNullValue();
            return "null";
        }

        writer.WriteStartObject();
        writer.WriteString("kind", "entArray");
        writer.WriteNumber("count", items.Length);
        writer.WriteBoolean("truncated", items.Length > MaxEntArrayItems);
        writer.WriteStartArray("items");

        var take = Math.Min(items.Length, MaxEntArrayItems);

        for (var i = 0; i < take; i++)
            WriteEntObject(writer, project(items[i]), scopeId, entTable);

        writer.WriteEndArray();
        writer.WriteEndObject();
        return $"{items.Length} Ents";
    }
}
