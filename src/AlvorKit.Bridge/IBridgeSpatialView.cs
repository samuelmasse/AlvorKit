namespace AlvorKit;

/// <summary>Optional dev-only adapter exposing active camera pose and world-space Ent transforms for POV and freecam views.</summary>
public interface IBridgeSpatialView
{
    /// <summary>Captures the active camera pose for <paramref name="scope"/> when a spatial scene is active.</summary>
    bool TryCaptureCamera(InjectorScope scope, out BridgeCameraSnapshot camera);

    /// <summary>Retrieves world-space position and bounds for <paramref name="ent"/> inside <paramref name="scope"/>.</summary>
    bool TryGetTransform(InjectorScope scope, Ent ent, out BridgeEntTransform transform);
}
