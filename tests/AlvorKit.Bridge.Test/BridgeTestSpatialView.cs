namespace AlvorKit;

/// <summary>Test Z-up spatial view supplying a fixed camera pose and reading Position/Orientation from test Ents.</summary>
/// <param name="targetScope">Scope exposing spatial data.</param>
/// <param name="camera">Camera snapshot returned for <paramref name="targetScope"/>.</param>
internal class BridgeTestSpatialView(InjectorScope targetScope, BridgeCameraSnapshot camera) : IBridgeSpatialView
{
    /// <inheritdoc />
    public bool TryCaptureCamera(InjectorScope scope, out BridgeCameraSnapshot snapshot)
    {
        if (ReferenceEquals(scope, targetScope))
        {
            snapshot = camera;
            return true;
        }

        snapshot = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetTransform(InjectorScope scope, Ent ent, out BridgeEntTransform transform)
    {
        if (!ReferenceEquals(scope, targetScope) || !ent.HasPosition)
        {
            transform = default;
            return false;
        }

        Vec3? forward = ent.HasOrientation ? ent.Orientation * Vec3.UnitX : Vec3.UnitX;
        transform = new(ent.Position, forward, 0.6f, null);
        return true;
    }
}
