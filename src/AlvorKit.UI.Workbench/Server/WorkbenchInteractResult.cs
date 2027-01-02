namespace AlvorKit;

/// <summary>Result payload returned by <c>POST /api/interact</c> and published on the SSE <c>interaction</c> event.</summary>
/// <param name="Ok">Whether the interaction located and acted upon its target.</param>
/// <param name="Action">Interaction action executed.</param>
/// <param name="Query">Text or key query supplied by the caller.</param>
/// <param name="ResolvedPath">Slash-delimited UI path of the resolved control, when applicable.</param>
/// <param name="UiKey">Optional semantic UI key of the resolved control.</param>
/// <param name="X">Target screen X coordinate in physical pixels.</param>
/// <param name="Y">Target screen Y coordinate in physical pixels.</param>
/// <param name="TimestampUtc">UTC execution timestamp.</param>
/// <param name="Error">Error message when <paramref name="Ok"/> is <see langword="false"/>.</param>
public record WorkbenchInteractResult(
    bool Ok,
    string Action,
    string? Query,
    string? ResolvedPath,
    string? UiKey,
    float X,
    float Y,
    DateTimeOffset TimestampUtc,
    string? Error);
