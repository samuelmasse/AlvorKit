namespace AlvorKit;

/// <summary>Represents a 3D translation, rotation, and scale transform.</summary>
/// <param name="Position">Translation in parent or world space.</param>
/// <param name="Rotation">Orientation quaternion.</param>
/// <param name="Scale">Per-axis scale factors.</param>
public readonly record struct Transform3(Vec3 Position, Quat Rotation, Vec3 Scale)
{
    /// <summary>Gets the identity transform with zero translation, identity rotation, and unit scale.</summary>
    public static Transform3 Identity => new(Vec3.Zero, Quat.Identity, Vec3.One);

    /// <summary>Gets the column-major 4x4 matrix corresponding to <c>T * R * S</c>.</summary>
    public Mat4 Matrix => Mat4.CreateTranslation(Position) * Mat4.CreateRotation(Rotation) * Mat4.CreateScale(Scale);

    /// <summary>Gets the inverse TRS transform (exact for rigid and uniform-scale transforms).</summary>
    public Transform3 Inverse
    {
        get
        {
            var inverseRotation = Rotation.Inverted;
            var inverseScale = InverseScale;
            var inversePosition = (inverseRotation * -Position) * inverseScale;
            return new(inversePosition, inverseRotation, inverseScale);
        }
    }

    private Vec3 InverseScale => new(
        Scale.X == 0f ? 0f : 1f / Scale.X,
        Scale.Y == 0f ? 0f : 1f / Scale.Y,
        Scale.Z == 0f ? 0f : 1f / Scale.Z);

    /// <summary>Creates a rigid transform with unit scale.</summary>
    public Transform3(Vec3 position, Quat rotation) : this(position, rotation, Vec3.One) { }

    /// <summary>Creates a transform with uniform scalar scale.</summary>
    public Transform3(Vec3 position, Quat rotation, float scale) : this(position, rotation, new Vec3(scale)) { }

    /// <summary>Transforms a local-space point into parent space.</summary>
    public Vec3 TransformPoint(Vec3 point) => Position + (Rotation * (point * Scale));

    /// <summary>Transforms a local-space direction vector into parent space without translation.</summary>
    public Vec3 TransformDirection(Vec3 direction) => Rotation * (direction * Scale);

    /// <summary>Transforms a parent-space point back into local space, supporting non-uniform scale exactly.</summary>
    public Vec3 InverseTransformPoint(Vec3 point) => (Rotation.Inverted * (point - Position)) * InverseScale;

    /// <summary>Transforms a parent-space direction back into local space, supporting non-uniform scale exactly.</summary>
    public Vec3 InverseTransformDirection(Vec3 direction) => (Rotation.Inverted * direction) * InverseScale;

    /// <summary>Blends two transforms using linear position/scale interpolation and shortest-arc slerp.</summary>
    public static Transform3 Blend(Transform3 from, Transform3 to, float amount) => new(
        Vec3.Lerp(from.Position, to.Position, amount),
        Quat.Slerp(from.Rotation, to.Rotation, amount),
        Vec3.Lerp(from.Scale, to.Scale, amount));

    /// <summary>Composes a parent transform with a child transform.</summary>
    public static Transform3 operator *(Transform3 parent, Transform3 child) => new(
        parent.TransformPoint(child.Position),
        (parent.Rotation * child.Rotation).NormalizedOrIdentity,
        parent.Scale * child.Scale);
}
