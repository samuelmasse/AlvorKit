namespace AlvorKit;

/// <summary>Parses JSON array or object payloads into AlvorKit vector, quaternion, and box value types.</summary>
internal static class BridgeMathsValueParser
{
    /// <summary>Returns whether <paramref name="type"/> is an AlvorKit maths type supported by this parser.</summary>
    internal static bool IsMathsType(Type type) =>
        type == typeof(Vec2) || type == typeof(Vec3) || type == typeof(Vec4) ||
        type == typeof(Vec2d) || type == typeof(Vec3d) || type == typeof(Vec4d) ||
        type == typeof(Vec2i) || type == typeof(Vec3i) || type == typeof(Vec4i) ||
        type == typeof(Vec2u) || type == typeof(Vec3u) || type == typeof(Vec4u) ||
        type == typeof(Quat) || type == typeof(Box2) || type == typeof(Box3) ||
        type == typeof(Box2d) || type == typeof(Box3d);

    /// <summary>Attempts to parse <paramref name="json"/> into an AlvorKit maths struct of <paramref name="type"/>.</summary>
    internal static bool TryParse(Type type, JsonElement json, out object? value, out string? error)
    {
        value = null;
        error = null;

        if (type == typeof(Vec2) && TryFloatTuple(json, 2, out var f2)) { value = new Vec2(f2[0], f2[1]); return true; }
        if (type == typeof(Vec3) && TryFloatTuple(json, 3, out var f3)) { value = new Vec3(f3[0], f3[1], f3[2]); return true; }
        if (type == typeof(Vec4) && TryFloatTuple(json, 4, out var f4)) { value = new Vec4(f4[0], f4[1], f4[2], f4[3]); return true; }
        if (type == typeof(Vec2d) && TryDoubleTuple(json, 2, out var d2)) { value = new Vec2d(d2[0], d2[1]); return true; }
        if (type == typeof(Vec3d) && TryDoubleTuple(json, 3, out var d3)) { value = new Vec3d(d3[0], d3[1], d3[2]); return true; }
        if (type == typeof(Vec4d) && TryDoubleTuple(json, 4, out var d4)) { value = new Vec4d(d4[0], d4[1], d4[2], d4[3]); return true; }
        if (type == typeof(Quat) && TryFloatTuple(json, 4, out var q4)) { value = new Quat(q4[0], q4[1], q4[2], q4[3]); return true; }
        if (type == typeof(Vec2i) && TryIntTuple(json, 2, out var i2)) { value = new Vec2i(i2[0], i2[1]); return true; }
        if (type == typeof(Vec3i) && TryIntTuple(json, 3, out var i3)) { value = new Vec3i(i3[0], i3[1], i3[2]); return true; }
        if (type == typeof(Vec4i) && TryIntTuple(json, 4, out var i4)) { value = new Vec4i(i4[0], i4[1], i4[2], i4[3]); return true; }
        if (type == typeof(Vec2u) && TryUIntTuple(json, 2, out var u2)) { value = new Vec2u(u2[0], u2[1]); return true; }
        if (type == typeof(Vec3u) && TryUIntTuple(json, 3, out var u3)) { value = new Vec3u(u3[0], u3[1], u3[2]); return true; }
        if (type == typeof(Vec4u) && TryUIntTuple(json, 4, out var u4)) { value = new Vec4u(u4[0], u4[1], u4[2], u4[3]); return true; }

        if (type == typeof(Box2) && TryBox(json, 2, out var b2Min, out var b2Max))
        {
            value = new Box2(new(b2Min[0], b2Min[1]), new(b2Max[0], b2Max[1]));
            return true;
        }

        if (type == typeof(Box3) && TryBox(json, 3, out var b3Min, out var b3Max))
        {
            value = new Box3(new(b3Min[0], b3Min[1], b3Min[2]), new(b3Max[0], b3Max[1], b3Max[2]));
            return true;
        }

        if (type == typeof(Box2d) && TryDoubleBox(json, 2, out var bd2Min, out var bd2Max))
        {
            value = new Box2d(new(bd2Min[0], bd2Min[1]), new(bd2Max[0], bd2Max[1]));
            return true;
        }

        if (type == typeof(Box3d) && TryDoubleBox(json, 3, out var bd3Min, out var bd3Max))
        {
            value = new Box3d(new(bd3Min[0], bd3Min[1], bd3Min[2]), new(bd3Max[0], bd3Max[1], bd3Max[2]));
            return true;
        }

        if (IsMathsType(type))
            error = $"Invalid JSON shape for '{type.Name}'.";

        return false;
    }

    private static bool TryDoubleTuple(JsonElement json, int count, out double[] values)
    {
        values = new double[count];

        if (json.ValueKind == JsonValueKind.Array && json.GetArrayLength() == count)
        {
            for (var i = 0; i < count; i++)
            {
                if (json[i].ValueKind != JsonValueKind.Number || !json[i].TryGetDouble(out values[i]))
                    return false;
            }

            return true;
        }

        if (json.ValueKind != JsonValueKind.Object)
            return false;

        string[] keys = ["x", "y", "z", "w"];

        for (var i = 0; i < count; i++)
        {
            if (!TryGetPropertyIgnoreCase(json, keys[i], out var elem)
                || elem.ValueKind != JsonValueKind.Number || !elem.TryGetDouble(out values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFloatTuple(JsonElement json, int count, out float[] values)
    {
        values = new float[count];

        if (json.ValueKind == JsonValueKind.Array && json.GetArrayLength() == count)
        {
            for (var i = 0; i < count; i++)
            {
                if (json[i].ValueKind != JsonValueKind.Number || !json[i].TryGetSingle(out values[i]))
                    return false;
            }

            return true;
        }

        if (json.ValueKind != JsonValueKind.Object)
            return false;

        string[] keys = ["x", "y", "z", "w"];

        for (var i = 0; i < count; i++)
        {
            if (!TryGetPropertyIgnoreCase(json, keys[i], out var elem)
                || elem.ValueKind != JsonValueKind.Number || !elem.TryGetSingle(out values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryIntTuple(JsonElement json, int count, out int[] values)
    {
        values = new int[count];

        if (!TryFloatTuple(json, count, out var floats))
            return false;

        for (var i = 0; i < count; i++)
            values[i] = (int)MathF.Round(floats[i]);

        return true;
    }

    private static bool TryUIntTuple(JsonElement json, int count, out uint[] values)
    {
        values = new uint[count];

        if (!TryFloatTuple(json, count, out var floats))
            return false;

        for (var i = 0; i < count; i++)
            values[i] = (uint)Math.Max(0, MathF.Round(floats[i]));

        return true;
    }

    private static bool TryBox(JsonElement json, int dims, out float[] min, out float[] max)
    {
        min = [];
        max = [];
        return json.ValueKind == JsonValueKind.Object
            && TryGetPropertyIgnoreCase(json, "min", out var minEl)
            && TryGetPropertyIgnoreCase(json, "max", out var maxEl)
            && TryFloatTuple(minEl, dims, out min)
            && TryFloatTuple(maxEl, dims, out max);
    }

    private static bool TryDoubleBox(JsonElement json, int dims, out double[] min, out double[] max)
    {
        min = [];
        max = [];
        return json.ValueKind == JsonValueKind.Object
            && TryGetPropertyIgnoreCase(json, "min", out var minEl)
            && TryGetPropertyIgnoreCase(json, "max", out var maxEl)
            && TryDoubleTuple(minEl, dims, out min)
            && TryDoubleTuple(maxEl, dims, out max);
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.TryGetProperty(name, out value))
            return true;

        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
