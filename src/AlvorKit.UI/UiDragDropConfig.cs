namespace AlvorKit;

/// <summary>Drag threshold, click-pickup mode, and ghost offset settings for <see cref="UiDragDrop{TPayload}"/>.</summary>
/// <param name="DragThreshold">Pointer movement distance in logical UI units before a press transitions into a drag.</param>
/// <param name="AllowClickPickup">When true, clicking a source without dragging picks the payload up until the next click drops it.</param>
/// <param name="GhostOffset">Logical UI offset applied to the floating drag ghost relative to the cursor.</param>
public readonly record struct UiDragDropConfig(float DragThreshold, bool AllowClickPickup, Vec2 GhostOffset)
{
    /// <summary>Gets the default press-drag-release configuration with a 4-unit deadzone and click-pickup disabled.</summary>
    public static UiDragDropConfig Default => new(4f, false, Vec2.Zero);

    /// <summary>Creates a configuration enabling both press-drag-release and click-pickup/click-drop gestures.</summary>
    public static UiDragDropConfig WithClickPickup(float dragThreshold) => new(dragThreshold, true, Vec2.Zero);
}
