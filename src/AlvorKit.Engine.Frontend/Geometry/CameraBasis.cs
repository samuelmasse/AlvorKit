namespace AlvorKit;

/// <summary>Defines the default right-handed reference axes for a <see cref="Camera3D"/>.</summary>
/// <param name="Forward">Default forward axis before yaw and pitch are applied.</param>
/// <param name="Right">Default right axis perpendicular to forward and up.</param>
/// <param name="Up">Default vertical up axis around which yaw rotates.</param>
public readonly record struct CameraBasis(Vec3 Forward, Vec3 Right, Vec3 Up)
{
    /// <summary>Standard OpenGL Y-up basis with forward along -Z and right along +X.</summary>
    public static CameraBasis YUp => new((0, 0, -1), (1, 0, 0), (0, 1, 0));

    /// <summary>Z-up basis with forward along +X and right along -Y.</summary>
    public static CameraBasis ZUp => new((1, 0, 0), (0, -1, 0), (0, 0, 1));
}
