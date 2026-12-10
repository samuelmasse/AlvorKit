namespace AlvorKit;

/// <summary>Wire-safe inspected representation of one sparse or archetypal component on a live Ent.</summary>
/// <param name="Name">Concise group-qualified component display name.</param>
/// <param name="Group">Declaring or archetypal component group name, if any.</param>
/// <param name="Storage">Storage layout kind (Sparse or Archetypal).</param>
/// <param name="ValueType">Full CLR name of the stored component value type.</param>
/// <param name="Display">Compact single-line human-readable preview of the value.</param>
/// <param name="Value">Structured JSON value (primitive, linked Ent reference, array, or bounded object).</param>
/// <param name="Editable">Whether this component supports live editing via POST.</param>
/// <param name="EnumValues">Declared enum member names when the component value type is an enum, or null.</param>
public record BridgeEntComponentInfo(
    string Name,
    string? Group,
    string Storage,
    string ValueType,
    string Display,
    JsonElement Value,
    bool Editable,
    string[]? EnumValues);
