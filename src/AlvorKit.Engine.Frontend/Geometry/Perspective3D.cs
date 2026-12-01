namespace AlvorKit;

/// <summary>Mutable 3D perspective matrices derived from a canvas and camera.</summary>
public class Perspective3D
{
    private float fov = 70;
    private float near = 0.1f;
    private float far = 1000f;
    private Mat4 view;
    private Mat4 projection;
    private ProjectionDepthRange depthRange = ProjectionDepthRange.NegativeOneToOne;

    /// <summary>Gets a mutable vertical field of view in degrees.</summary>
    public ref float Fov => ref fov;
    /// <summary>Gets a mutable near clipping plane distance.</summary>
    public ref float Near => ref near;
    /// <summary>Gets a mutable far clipping plane distance.</summary>
    public ref float Far => ref far;
    /// <summary>Gets the latest view matrix.</summary>
    public ref Mat4 View => ref view;
    /// <summary>Gets the latest projection matrix.</summary>
    public ref Mat4 Projection => ref projection;

    /// <summary>Computes view and projection matrices using the OpenGL negative-one-to-one depth range.</summary>
    public void ComputeMatrix(Vec2 canvas, Camera3D camera) =>
        ComputeMatrix(canvas, camera, ProjectionDepthRange.NegativeOneToOne);

    /// <summary>Computes view and projection matrices for the canvas, camera, and clip-space depth range.</summary>
    public void ComputeMatrix(Vec2 canvas, Camera3D camera, ProjectionDepthRange depthRange)
    {
        this.depthRange = depthRange;
        var fovy = fov * float.Pi / 180f;
        var aspect = canvas.X / canvas.Y;
        view = Mat4.LookAt(camera.Offset, camera.Offset + camera.LookAt, camera.Up);
        projection = Mat4.CreatePerspectiveFieldOfView(fovy, aspect, near, far, ProjectionHandedness.Right, depthRange);
    }

    /// <summary>Projects a world-space point into top-left viewport coordinates, returning false if behind the camera.</summary>
    public bool TryProject(Vec3 worldPoint, Vec2 viewportSize, out Vec2 screenPoint)
    {
        var clip = projection * view * new Vec4(worldPoint, 1f);

        if (clip.W <= 0.0001f || viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            screenPoint = Vec2.Zero;
            return false;
        }

        var ndc = clip.Xy / clip.W;
        screenPoint = new(((ndc.X * 0.5f) + 0.5f) * viewportSize.X, (0.5f - (ndc.Y * 0.5f)) * viewportSize.Y);
        return true;
    }

    /// <summary>Unprojects a top-left viewport coordinate into a world-space ray originating on the near plane.</summary>
    public Ray3 Unproject(Vec2 screenPoint, Vec2 viewportSize)
    {
        if (viewportSize.X <= 0f || viewportSize.Y <= 0f || !Mat4.TryInvert(projection * view, out var inverse))
            return default;

        var ndcX = ((screenPoint.X / viewportSize.X) * 2f) - 1f;
        var ndcY = 1f - ((screenPoint.Y / viewportSize.Y) * 2f);
        var nearNdcZ = depthRange == ProjectionDepthRange.ZeroToOne ? 0f : -1f;
        var nearClip = inverse * new Vec4(ndcX, ndcY, nearNdcZ, 1f);
        var farClip = inverse * new Vec4(ndcX, ndcY, 1f, 1f);

        if (MathF.Abs(nearClip.W) <= 1e-6f || MathF.Abs(farClip.W) <= 1e-6f)
            return default;

        var nearWorld = nearClip.Xyz / nearClip.W;
        var farWorld = farClip.Xyz / farClip.W;
        return new(nearWorld, (farWorld - nearWorld).NormalizedOrZero);
    }
}
