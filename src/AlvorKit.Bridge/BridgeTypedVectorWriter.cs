namespace AlvorKit;

/// <summary>Formats double, signed integer, and unsigned integer AlvorKit vector primitives without boxing.</summary>
internal static class BridgeTypedVectorWriter
{
    /// <summary>Attempts to write a double, int, or uint vector value without boxing.</summary>
    internal static bool TryWrite<T>(Utf8JsonWriter writer, in T value, out string display)
    {
        if (typeof(T) == typeof(Vec2d))
        {
            var v = Unsafe.As<T, Vec2d>(ref Unsafe.AsRef(in value));
            display = WriteVec2d(writer, v.X, v.Y);
            return true;
        }

        if (typeof(T) == typeof(Vec3d))
        {
            var v = Unsafe.As<T, Vec3d>(ref Unsafe.AsRef(in value));
            display = WriteVec3d(writer, v.X, v.Y, v.Z);
            return true;
        }

        if (typeof(T) == typeof(Vec4d))
        {
            var v = Unsafe.As<T, Vec4d>(ref Unsafe.AsRef(in value));
            display = WriteVec4d(writer, v.X, v.Y, v.Z, v.W);
            return true;
        }

        if (typeof(T) == typeof(Vec2i))
        {
            var v = Unsafe.As<T, Vec2i>(ref Unsafe.AsRef(in value));
            display = WriteVec2i(writer, v.X, v.Y);
            return true;
        }

        if (typeof(T) == typeof(Vec3i))
        {
            var v = Unsafe.As<T, Vec3i>(ref Unsafe.AsRef(in value));
            display = WriteVec3i(writer, v.X, v.Y, v.Z);
            return true;
        }

        if (typeof(T) == typeof(Vec4i))
        {
            var v = Unsafe.As<T, Vec4i>(ref Unsafe.AsRef(in value));
            display = WriteVec4i(writer, v.X, v.Y, v.Z, v.W);
            return true;
        }

        if (typeof(T) == typeof(Vec2u))
        {
            var v = Unsafe.As<T, Vec2u>(ref Unsafe.AsRef(in value));
            display = WriteVec2u(writer, v.X, v.Y);
            return true;
        }

        if (typeof(T) == typeof(Vec3u))
        {
            var v = Unsafe.As<T, Vec3u>(ref Unsafe.AsRef(in value));
            display = WriteVec3u(writer, v.X, v.Y, v.Z);
            return true;
        }

        if (typeof(T) == typeof(Vec4u))
        {
            var v = Unsafe.As<T, Vec4u>(ref Unsafe.AsRef(in value));
            display = WriteVec4u(writer, v.X, v.Y, v.Z, v.W);
            return true;
        }

        if (typeof(T) == typeof(Box2d))
        {
            var b = Unsafe.As<T, Box2d>(ref Unsafe.AsRef(in value));
            display = WriteBox2d(writer, b);
            return true;
        }

        if (typeof(T) == typeof(Box3d))
        {
            var b = Unsafe.As<T, Box3d>(ref Unsafe.AsRef(in value));
            display = WriteBox3d(writer, b);
            return true;
        }

        display = "";
        return false;
    }

    /// <summary>Attempts to write a boxed double, int, or uint vector or double box value.</summary>
    internal static bool TryWriteBoxed(Utf8JsonWriter writer, object value)
    {
        switch (value)
        {
            case Vec2d v: WriteVec2d(writer, v.X, v.Y); return true;
            case Vec3d v: WriteVec3d(writer, v.X, v.Y, v.Z); return true;
            case Vec4d v: WriteVec4d(writer, v.X, v.Y, v.Z, v.W); return true;
            case Vec2i v: WriteVec2i(writer, v.X, v.Y); return true;
            case Vec3i v: WriteVec3i(writer, v.X, v.Y, v.Z); return true;
            case Vec4i v: WriteVec4i(writer, v.X, v.Y, v.Z, v.W); return true;
            case Vec2u v: WriteVec2u(writer, v.X, v.Y); return true;
            case Vec3u v: WriteVec3u(writer, v.X, v.Y, v.Z); return true;
            case Vec4u v: WriteVec4u(writer, v.X, v.Y, v.Z, v.W); return true;
            case Box2d b: WriteBox2d(writer, b); return true;
            case Box3d b: WriteBox3d(writer, b); return true;
            default: return false;
        }
    }

    private static string WriteVec2d(Utf8JsonWriter w, double x, double y)
    {
        w.WriteStartObject();
        w.WriteString("kind", "vec2");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteDouble(w, x);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteDouble(w, y);
        w.WriteEndObject();
        return $"({Fmt(x)}, {Fmt(y)})";
    }

    private static string WriteVec3d(Utf8JsonWriter w, double x, double y, double z)
    {
        w.WriteStartObject();
        w.WriteString("kind", "vec3");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteDouble(w, x);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteDouble(w, y);
        w.WritePropertyName("z"); BridgeObjectWriter.WriteDouble(w, z);
        w.WriteEndObject();
        return $"({Fmt(x)}, {Fmt(y)}, {Fmt(z)})";
    }

    private static string WriteVec4d(Utf8JsonWriter w, double x, double y, double z, double q)
    {
        w.WriteStartObject();
        w.WriteString("kind", "vec4");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteDouble(w, x);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteDouble(w, y);
        w.WritePropertyName("z"); BridgeObjectWriter.WriteDouble(w, z);
        w.WritePropertyName("w"); BridgeObjectWriter.WriteDouble(w, q);
        w.WriteEndObject();
        return $"({Fmt(x)}, {Fmt(y)}, {Fmt(z)}, {Fmt(q)})";
    }

    private static string WriteVec2i(Utf8JsonWriter w, int x, int y)
    {
        w.WriteStartObject(); w.WriteString("kind", "vec2"); w.WriteNumber("x", x); w.WriteNumber("y", y); w.WriteEndObject();
        return $"({x}, {y})";
    }

    private static string WriteVec3i(Utf8JsonWriter w, int x, int y, int z)
    {
        w.WriteStartObject(); w.WriteString("kind", "vec3");
        w.WriteNumber("x", x); w.WriteNumber("y", y); w.WriteNumber("z", z); w.WriteEndObject();
        return $"({x}, {y}, {z})";
    }

    private static string WriteVec4i(Utf8JsonWriter w, int x, int y, int z, int q)
    {
        w.WriteStartObject(); w.WriteString("kind", "vec4");
        w.WriteNumber("x", x); w.WriteNumber("y", y); w.WriteNumber("z", z); w.WriteNumber("w", q); w.WriteEndObject();
        return $"({x}, {y}, {z}, {q})";
    }

    private static string WriteVec2u(Utf8JsonWriter w, uint x, uint y)
    {
        w.WriteStartObject(); w.WriteString("kind", "vec2"); w.WriteNumber("x", x); w.WriteNumber("y", y); w.WriteEndObject();
        return $"({x}, {y})";
    }

    private static string WriteVec3u(Utf8JsonWriter w, uint x, uint y, uint z)
    {
        w.WriteStartObject(); w.WriteString("kind", "vec3");
        w.WriteNumber("x", x); w.WriteNumber("y", y); w.WriteNumber("z", z); w.WriteEndObject();
        return $"({x}, {y}, {z})";
    }

    private static string WriteVec4u(Utf8JsonWriter w, uint x, uint y, uint z, uint q)
    {
        w.WriteStartObject(); w.WriteString("kind", "vec4");
        w.WriteNumber("x", x); w.WriteNumber("y", y); w.WriteNumber("z", z); w.WriteNumber("w", q); w.WriteEndObject();
        return $"({x}, {y}, {z}, {q})";
    }

    private static string WriteBox2d(Utf8JsonWriter w, Box2d b)
    {
        w.WriteStartObject();
        w.WriteString("kind", "box2");
        w.WritePropertyName("min"); var minText = WriteVec2d(w, b.Min.X, b.Min.Y);
        w.WritePropertyName("max"); var maxText = WriteVec2d(w, b.Max.X, b.Max.Y);
        w.WriteEndObject();
        return $"[{minText} .. {maxText}]";
    }

    private static string WriteBox3d(Utf8JsonWriter w, Box3d b)
    {
        w.WriteStartObject();
        w.WriteString("kind", "box3");
        w.WritePropertyName("min"); var minText = WriteVec3d(w, b.Min.X, b.Min.Y, b.Min.Z);
        w.WritePropertyName("max"); var maxText = WriteVec3d(w, b.Max.X, b.Max.Y, b.Max.Z);
        w.WriteEndObject();
        return $"[{minText} .. {maxText}]";
    }

    private static string Fmt(double v) =>
        double.IsFinite(v) ? v.ToString("0.###", CultureInfo.InvariantCulture) : v.ToString(CultureInfo.InvariantCulture);
}
