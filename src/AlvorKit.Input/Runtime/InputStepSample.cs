namespace AlvorKit;

/// <summary>Zero-allocation per-tick evaluation result for a single <see cref="InputStep"/>.</summary>
internal readonly struct InputStepSample(
    bool down,
    bool pressed,
    bool released,
    bool repeated,
    float scalar,
    Vec2 vector,
    int matchedSlot,
    bool isDelta)
{
    public bool Down => down;
    public bool Pressed => pressed;
    public bool Released => released;
    public bool Repeated => repeated;
    public float Scalar => scalar;
    public Vec2 Vector => vector;
    public int MatchedSlot => matchedSlot;
    public bool IsDelta => isDelta;
}
