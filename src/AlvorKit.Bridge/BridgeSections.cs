namespace AlvorKit;

/// <summary>Describes one custom runtime inspection section available on a scope.</summary>
/// <param name="Name">URL slug identifier used in <c>GET /api/scopes/{id}/sections/{name}</c>.</param>
/// <param name="Title">Human-readable tab or heading title.</param>
/// <param name="Kind">Payload rendering hint (<c>kv</c>, <c>table</c>, <c>mixed</c>, or <c>json</c>).</param>
public record BridgeSectionInfo(string Name, string Title, string Kind);

/// <summary>Structured payload returned by <c>GET /api/scopes/{id}/sections/{name}</c>.</summary>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="Name">Section slug identifier.</param>
/// <param name="Title">Human-readable section title.</param>
/// <param name="Kind">Payload rendering hint (<c>kv</c>, <c>table</c>, <c>mixed</c>, or <c>json</c>).</param>
/// <param name="Payload">Arbitrary wire-safe JSON-serializable section payload.</param>
public record BridgeSectionData(long ScopeId, string Name, string Title, string Kind, object Payload);

/// <summary>Listing of custom runtime inspection sections registered for a scope.</summary>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="Sections">Ordered descriptors of sections available on this scope.</param>
public record BridgeScopeSections(long ScopeId, BridgeSectionInfo[] Sections);

/// <summary>Provider exposing game-specific structured inspection sections for an <see cref="InjectorScope"/>.</summary>
public interface IBridgeSectionProvider
{
    /// <summary>Appends section descriptors supported on <paramref name="scope"/> to <paramref name="sections"/>.</summary>
    void CollectSections(InjectorScope scope, List<BridgeSectionInfo> sections);

    /// <summary>Inspects section <paramref name="sectionName"/> on <paramref name="scope"/> on the frame thread.</summary>
    bool TryInspect(InjectorScope scope, long scopeId, string sectionName, out BridgeSectionData data);
}
