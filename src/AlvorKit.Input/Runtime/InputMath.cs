namespace AlvorKit;

/// <summary>Pure mathematical helpers for deadzones, response curves, trigger hysteresis, SOCD, and circular clamping.</summary>
public static class InputMath
{
    /// <summary>Applies radial or axial inner/outer deadzone rescaling to a 2D analog stick vector.</summary>
    public static Vec2 ApplyDeadzone(Vec2 raw, float inner, float outer, InputDeadzoneMode mode)
    {
        var min = Math.Clamp(inner, 0f, 0.99f);
        var max = Math.Clamp(outer, min + 0.01f, 1f);

        if (mode == InputDeadzoneMode.Axial)
            return new(RescaleAxis(raw.X, min, max), RescaleAxis(raw.Y, min, max));

        var length = raw.Length;

        if (length <= min)
            return Vec2.Zero;

        var scaled = Math.Clamp((length - min) / (max - min), 0f, 1f);
        return raw * (scaled / length);
    }

    /// <summary>Rescales a single signed axis through an inner and outer deadzone.</summary>
    public static float RescaleAxis(float value, float inner, float outer)
    {
        var abs = MathF.Abs(value);

        if (abs <= inner)
            return 0f;

        var scaled = Math.Clamp((abs - inner) / MathF.Max(0.001f, outer - inner), 0f, 1f);
        return MathF.CopySign(scaled, value);
    }

    /// <summary>Applies a symmetric power response curve while preserving vector direction.</summary>
    public static Vec2 ApplyCurve(Vec2 normalized, float exponent)
    {
        if (exponent <= 0f || MathF.Abs(exponent - 1f) < 0.0001f)
            return normalized;

        var length = normalized.Length;

        if (length <= 0f)
            return Vec2.Zero;

        var curved = MathF.Pow(Math.Clamp(length, 0f, 1f), exponent);
        return normalized * (curved / length);
    }

    /// <summary>Evaluates analog trigger digital state with press/release hysteresis.</summary>
    public static bool EvaluateTriggerHysteresis(float value, bool wasActive, float pressThreshold, float releaseThreshold)
    {
        var release = Math.Clamp(releaseThreshold, 0.01f, pressThreshold);
        return wasActive ? value >= release : value >= pressThreshold;
    }

    /// <summary>Resolves simultaneous opposing cardinal directions according to <paramref name="mode"/>.</summary>
    public static float ResolveSocd(bool negative, bool positive, int lastDirection, InputSocdMode mode)
    {
        if (negative == positive)
        {
            if (!negative)
                return 0f;

            return mode switch
            {
                InputSocdMode.LastInputWins => lastDirection,
                InputSocdMode.PreferPositive => 1f,
                InputSocdMode.PreferNegative => -1f,
                _ => 0f
            };
        }

        return positive ? 1f : -1f;
    }

    /// <summary>Clamps a 2D vector's magnitude to at most 1 without normalizing interior analog tilt.</summary>
    public static Vec2 ClampMagnitude(Vec2 value)
    {
        var lengthSq = value.LengthSquared;
        return lengthSq > 1f ? value / MathF.Sqrt(lengthSq) : value;
    }
}
