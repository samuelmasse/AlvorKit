namespace AlvorKit;

/// <summary>Produces a typed payload when a drag or click-pickup begins from a bound source node.</summary>
public delegate bool UiDragSource<TPayload>(out TPayload payload);
