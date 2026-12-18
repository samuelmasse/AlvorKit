namespace AlvorKit;

/// <summary>Accumulates fractional mouse-wheel or trackpad scroll deltas into integer steps.</summary>
public struct InputWheelAccumulator
{
    private float remainder;

    /// <summary>Gets the unconsumed fractional remainder.</summary>
    public readonly float Remainder => remainder;

    /// <summary>Accumulates <paramref name="delta"/> and returns whole integer steps toward zero.</summary>
    public int ConsumeSteps(float delta)
    {
        if (delta == 0f)
            return 0;

        if (remainder != 0f && MathF.Sign(delta) != MathF.Sign(remainder))
            remainder = 0f;

        remainder += delta;
        var steps = (int)MathF.Truncate(remainder);
        remainder -= steps;
        return steps;
    }

    /// <summary>Discards any accumulated remainder pointing past a clamping boundary.</summary>
    public void DiscardOutward(int boundarySign)
    {
        if (boundarySign != 0 && MathF.Sign(remainder) == Math.Sign(boundarySign))
            remainder = 0f;
    }

    /// <summary>Clears any accumulated fractional remainder.</summary>
    public void Reset() => remainder = 0f;
}
