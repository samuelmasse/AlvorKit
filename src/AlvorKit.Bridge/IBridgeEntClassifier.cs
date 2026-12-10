namespace AlvorKit;

/// <summary>Optional fast classifier paired with <see cref="IBridgeEntDescriber"/> to avoid allocations during large ECS scans.</summary>
public interface IBridgeEntClassifier
{
    /// <summary>Classifies <paramref name="ent"/> into a category and relevance score without allocating display strings.</summary>
    bool TryClassify(InjectorScope scope, Ent ent, out BridgeEntClassification classification);
}
