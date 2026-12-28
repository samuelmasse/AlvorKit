namespace AlvorKit;

/// <summary>Observable active-drag snapshot exposed by <see cref="UiDragDrop{TPayload}"/>.</summary>
/// <param name="IsActive">Whether a payload is currently being dragged or held on the cursor.</param>
/// <param name="Payload">Active payload value when <paramref name="IsActive"/> is true.</param>
/// <param name="HoveredTarget">Deepest bound drop target under the cursor, or default when none.</param>
/// <param name="CanDrop">Whether <paramref name="HoveredTarget"/> currently accepts <paramref name="Payload"/>.</param>
public readonly record struct UiDragStatus<TPayload>(bool IsActive, TPayload Payload, EntMut HoveredTarget, bool CanDrop);
