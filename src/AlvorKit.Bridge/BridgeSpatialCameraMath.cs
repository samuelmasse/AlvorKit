namespace AlvorKit;

/// <summary>Computes camera basis vectors and normalized screen-space frustum projections for spatial overlays.</summary>
internal static class BridgeSpatialCameraMath
{
    /// <summary>Builds an orthonormal camera basis and frustum half-angle tangents from <paramref name="camera"/>.</summary>
    internal static void ComputeCameraBasis(
        BridgeCameraSnapshot camera,
        out Vec3 forward,
        out Vec3 right,
        out Vec3 up,
        out float tanHalfV,
        out float tanHalfH)
    {
        var worldUp = NormalizeOrDefault(camera.WorldUp, Vec3.UnitY);
        forward = NormalizeOrDefault(camera.Forward, Vec3.UnitX);
        var rawUp = NormalizeOrDefault(camera.Up, worldUp);
        right = Cross(forward, rawUp).NormalizedOrZero;

        if (right.LengthSquared < 0.0001f)
            right = Cross(forward, worldUp).NormalizedOrZero;

        if (right.LengthSquared < 0.0001f)
            right = Cross(forward, MathF.Abs(forward.X) < 0.9f ? Vec3.UnitX : Vec3.UnitY).NormalizedOrZero;

        up = Cross(right, forward).NormalizedOrZero;

        var fov = Math.Clamp(camera.VerticalFovRadians, 0.1f, MathF.PI - 0.1f);
        var aspect = camera.ViewportWidth > 0 && camera.ViewportHeight > 0
            ? (float)camera.ViewportWidth / camera.ViewportHeight
            : 16f / 9f;
        tanHalfV = MathF.Tan(fov * 0.5f);
        tanHalfH = Math.Max(0.001f, tanHalfV * aspect);
    }

    /// <summary>Projects a camera-relative world vector into normalized screen space and tests frustum visibility.</summary>
    internal static void ProjectPoint(
        Vec3 rel,
        Vec3 forward,
        Vec3 right,
        Vec3 up,
        float tanHalfV,
        float tanHalfH,
        out bool inFrustum,
        out float? screenX,
        out float? screenY)
    {
        var depth = Vec3.Dot(rel, forward);

        if (depth <= 0.02f)
        {
            inFrustum = false;
            screenX = null;
            screenY = null;
            return;
        }

        var x = Vec3.Dot(rel, right);
        var y = Vec3.Dot(rel, up);
        var ndcX = x / (depth * tanHalfH);
        var ndcY = y / (depth * tanHalfV);
        var sx = 0.5f + 0.5f * ndcX;
        var sy = 0.5f - 0.5f * ndcY;

        inFrustum = sx >= -0.05f && sx <= 1.05f && sy >= -0.05f && sy <= 1.05f;
        screenX = float.IsFinite(sx) ? sx : null;
        screenY = float.IsFinite(sy) ? sy : null;
    }

    /// <summary>Returns <paramref name="value"/> normalized when non-degenerate, or <paramref name="fallback"/>.</summary>
    internal static Vec3 NormalizeOrDefault(Vec3 value, Vec3 fallback) =>
        value.LengthSquared > 0.000001f ? value.NormalizedOrZero : fallback;

    private static Vec3 Cross(Vec3 a, Vec3 b) =>
        new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
}
