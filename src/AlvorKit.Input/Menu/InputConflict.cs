namespace AlvorKit;

/// <summary>Describes an existing binding or composite step that conflicts with a candidate input in an overlapping context.</summary>
/// <param name="ActionId">The conflicting action identifier.</param>
/// <param name="DisplayName">Human-readable name of the conflicting action.</param>
/// <param name="Category">Category of the conflicting action.</param>
/// <param name="Binding">The matching existing binding.</param>
/// <param name="SlotIndex">Zero-based index of the matching binding inside the conflicting action.</param>
/// <param name="StepIndex">Zero-based composite step index within <paramref name="Binding"/>, or <c>-1</c> for whole bindings.</param>
public readonly record struct InputConflict(
    InputActionId ActionId,
    string DisplayName,
    string Category,
    InputBinding Binding,
    int SlotIndex,
    int StepIndex);
