namespace AlvorKit;

/// <summary>Wire-safe count of how many inspected Ents currently carry a component.</summary>
/// <param name="Name">Concise group-qualified component display name.</param>
/// <param name="Storage">Storage layout kind (Sparse or Archetypal).</param>
/// <param name="Count">Number of scanned Ents carrying this component.</param>
public record BridgeComponentCount(string Name, string Storage, int Count);
