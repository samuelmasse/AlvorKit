namespace AlvorKit;

/// <summary>Optional dev-only adapter providing rich domain names, kinds, categories, and relevance for Ents in a scope.</summary>
public interface IBridgeEntDescriber
{
    /// <summary>Populates <paramref name="description"/> for <paramref name="ent"/> when this describer recognizes it.</summary>
    bool TryDescribe(InjectorScope scope, Ent ent, out BridgeEntDescription description);
}
