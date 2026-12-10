namespace AlvorKit;

/// <summary>Wire-safe summary of one <see cref="IEntIdxBag"/> service owned by a tracked scope.</summary>
/// <param name="Type">Full CLR name of the bag service implementation type.</param>
/// <param name="Count">Current dense member count maintained by this bag.</param>
public record BridgeBagInfo(string Type, int Count);
