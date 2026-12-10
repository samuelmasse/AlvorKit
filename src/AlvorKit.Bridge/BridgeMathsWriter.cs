namespace AlvorKit;

/// <summary>Formats AlvorKit math primitives compactly without expanding computed swizzle or matrix properties.</summary>
internal static class BridgeMathsWriter
{
    /// <summary>Attempts to write a math primitive value without boxing.</summary>
    internal static bool TryWrite<T>(Utf8JsonWriter writer, in T value, out string display)
    {
        if (typeof(T) == typeof(Vec2))
        {
            var v = Unsafe.As<T, Vec2>(ref Unsafe.AsRef(in value));
            display = WriteVec2(writer, v.X, v.Y);
            return true;
        }

        if (typeof(T) == typeof(Vec3))
        {
            var v = Unsafe.As<T, Vec3>(ref Unsafe.AsRef(in value));
            display = WriteVec3(writer, v.X, v.Y, v.Z);
            return true;
        }

        if (typeof(T) == typeof(Vec4))
        {
            var v = Unsafe.As<T, Vec4>(ref Unsafe.AsRef(in value));
            display = WriteVec4(writer, v.X, v.Y, v.Z, v.W);
            return true;
        }

        if (typeof(T) == typeof(Quat))
        {
            var q = Unsafe.As<T, Quat>(ref Unsafe.AsRef(in value));
            display = WriteQuat(writer, q);
            return true;
        }

        if (typeof(T) == typeof(Mat4))
        {
            var m = Unsafe.As<T, Mat4>(ref Unsafe.AsRef(in value));
            display = WriteMat4(writer, m);
            return true;
        }

        if (typeof(T) == typeof(Box2))
        {
            var b = Unsafe.As<T, Box2>(ref Unsafe.AsRef(in value));
            display = WriteBox2(writer, b);
            return true;
        }

        if (typeof(T) == typeof(Box3))
        {
            var b = Unsafe.As<T, Box3>(ref Unsafe.AsRef(in value));
            display = WriteBox3(writer, b);
            return true;
        }

        return BridgeTypedVectorWriter.TryWrite(writer, in value, out display);
    }

    /// <summary>Attempts to write a boxed math primitive encountered inside a nested struct or array.</summary>
    internal static bool TryWriteBoxed(Utf8JsonWriter writer, object value)
    {
        switch (value)
        {
            case Vec2 v: WriteVec2(writer, v.X, v.Y); return true;
            case Vec3 v: WriteVec3(writer, v.X, v.Y, v.Z); return true;
            case Vec4 v: WriteVec4(writer, v.X, v.Y, v.Z, v.W); return true;
            case Quat q: WriteQuat(writer, q); return true;
            case Mat4 m: WriteMat4(writer, m); return true;
            case Box2 b: WriteBox2(writer, b); return true;
            case Box3 b: WriteBox3(writer, b); return true;
            default: return BridgeTypedVectorWriter.TryWriteBoxed(writer, value);
        }
    }

    private static string WriteVec2(Utf8JsonWriter w, float x, float y)
    {
        w.WriteStartObject();
        w.WriteString("kind", "vec2");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteFloat(w, x);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteFloat(w, y);
        w.WriteEndObject();
        return $"({Fmt(x)}, {Fmt(y)})";
    }

    private static string WriteVec3(Utf8JsonWriter w, float x, float y, float z)
    {
        w.WriteStartObject();
        w.WriteString("kind", "vec3");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteFloat(w, x);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteFloat(w, y);
        w.WritePropertyName("z"); BridgeObjectWriter.WriteFloat(w, z);
        w.WriteEndObject();
        return $"({Fmt(x)}, {Fmt(y)}, {Fmt(z)})";
    }

    private static string WriteVec4(Utf8JsonWriter w, float x, float y, float z, float q)
    {
        w.WriteStartObject();
        w.WriteString("kind", "vec4");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteFloat(w, x);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteFloat(w, y);
        w.WritePropertyName("z"); BridgeObjectWriter.WriteFloat(w, z);
        w.WritePropertyName("w"); BridgeObjectWriter.WriteFloat(w, q);
        w.WriteEndObject();
        return $"({Fmt(x)}, {Fmt(y)}, {Fmt(z)}, {Fmt(q)})";
    }

    private static string WriteQuat(Utf8JsonWriter w, Quat q)
    {
        w.WriteStartObject();
        w.WriteString("kind", "quat");
        w.WritePropertyName("x"); BridgeObjectWriter.WriteFloat(w, q.X);
        w.WritePropertyName("y"); BridgeObjectWriter.WriteFloat(w, q.Y);
        w.WritePropertyName("z"); BridgeObjectWriter.WriteFloat(w, q.Z);
        w.WritePropertyName("w"); BridgeObjectWriter.WriteFloat(w, q.W);
        w.WriteEndObject();
        return $"({Fmt(q.X)}, {Fmt(q.Y)}, {Fmt(q.Z)}, {Fmt(q.W)})";
    }

    private static string WriteMat4(Utf8JsonWriter w, Mat4 m)
    {
        var t = m.Translation;
        w.WriteStartObject();
        w.WriteString("kind", "mat4");
        w.WritePropertyName("translation");
        WriteVec3(w, t.X, t.Y, t.Z);
        w.WriteEndObject();
        return $"Mat4 @ ({Fmt(t.X)}, {Fmt(t.Y)}, {Fmt(t.Z)})";
    }

    private static string WriteBox2(Utf8JsonWriter w, Box2 b)
    {
        w.WriteStartObject();
        w.WriteString("kind", "box2");
        w.WritePropertyName("min"); var minText = WriteVec2(w, b.Min.X, b.Min.Y);
        w.WritePropertyName("max"); var maxText = WriteVec2(w, b.Max.X, b.Max.Y);
        w.WriteEndObject();
        return $"[{minText} .. {maxText}]";
    }

    private static string WriteBox3(Utf8JsonWriter w, Box3 b)
    {
        w.WriteStartObject();
        w.WriteString("kind", "box3");
        w.WritePropertyName("min"); var minText = WriteVec3(w, b.Min.X, b.Min.Y, b.Min.Z);
        w.WritePropertyName("max"); var maxText = WriteVec3(w, b.Max.X, b.Max.Y, b.Max.Z);
        w.WriteEndObject();
        return $"[{minText} .. {maxText}]";
    }

    private static string Fmt(float v) =>
        float.IsFinite(v) ? v.ToString("0.###", CultureInfo.InvariantCulture) : v.ToString(CultureInfo.InvariantCulture);
}
