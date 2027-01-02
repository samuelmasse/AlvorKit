namespace AlvorKit;

/// <summary>Summary metadata for one registered menu story returned by <c>GET /api/stories</c>.</summary>
/// <param name="Id">Stable slash-delimited story identifier.</param>
/// <param name="Category">Display category grouping this story.</param>
/// <param name="IsReferenceGallery">Whether this story is part of the visual reference gallery.</param>
public record WorkbenchStorySummary(string Id, string Category, bool IsReferenceGallery);
