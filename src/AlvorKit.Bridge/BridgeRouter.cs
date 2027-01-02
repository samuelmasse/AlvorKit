namespace AlvorKit;

/// <summary>Parses parameterized AlvorBridge HTTP route paths into typed identifiers.</summary>
internal static class BridgeRouter
{
    private const string ScopesPrefix = "/api/scopes/";
    private const string ActionsPrefix = "/api/actions/";
    private const string ServicesSuffix = "/services";
    private const string EntsSuffix = "/ents";
    private const string EntsSegment = "/ents/";
    private const string ComponentsSegment = "/components/";
    private const string SpatialSuffix = "/spatial";
    private const string UiSuffix = "/ui";
    private const string UiAuditSuffix = "/ui/audit";
    private const string UiInteractSuffix = "/ui/interact";
    private const string GpuSuffix = "/gpu";
    private const string SectionsSuffix = "/sections";
    private const string SectionsSegment = "/sections/";
    private const string SnapshotsSuffix = "/snapshots";
    private const string DiffSuffix = "/diff";
    private const string EvalSuffix = "/eval";
    private const string FrameSuffix = "/frame.bmp";
    private const string FramePngSuffix = "/frame.png";

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/services</c>.</summary>
    internal static bool TryParseScopeServices(string path, out long scopeId) =>
        TryParseScopeSuffix(path, ServicesSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/ents</c>.</summary>
    internal static bool TryParseScopeEnts(string path, out long scopeId) =>
        TryParseScopeSuffix(path, EntsSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/spatial</c>.</summary>
    internal static bool TryParseScopeSpatial(string path, out long scopeId) =>
        TryParseScopeSuffix(path, SpatialSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/ui</c>.</summary>
    internal static bool TryParseScopeUi(string path, out long scopeId) =>
        TryParseScopeSuffix(path, UiSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/ui/audit</c>.</summary>
    internal static bool TryParseScopeUiAudit(string path, out long scopeId) =>
        TryParseScopeSuffix(path, UiAuditSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/ui/interact</c>.</summary>
    internal static bool TryParseScopeUiInteract(string path, out long scopeId) =>
        TryParseScopeSuffix(path, UiInteractSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/gpu</c>.</summary>
    internal static bool TryParseScopeGpu(string path, out long scopeId) =>
        TryParseScopeSuffix(path, GpuSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/sections</c>.</summary>
    internal static bool TryParseScopeSections(string path, out long scopeId) =>
        TryParseScopeSuffix(path, SectionsSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/snapshots</c>.</summary>
    internal static bool TryParseScopeSnapshots(string path, out long scopeId) =>
        TryParseScopeSuffix(path, SnapshotsSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/diff</c>.</summary>
    internal static bool TryParseScopeDiff(string path, out long scopeId) =>
        TryParseScopeSuffix(path, DiffSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/eval</c>.</summary>
    internal static bool TryParseScopeEval(string path, out long scopeId) =>
        TryParseScopeSuffix(path, EvalSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/frame.bmp</c>.</summary>
    internal static bool TryParseScopeFrame(string path, out long scopeId) =>
        TryParseScopeSuffix(path, FrameSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/frame.png</c>.</summary>
    internal static bool TryParseScopeFramePng(string path, out long scopeId) =>
        TryParseScopeSuffix(path, FramePngSuffix, out scopeId);

    /// <summary>Attempts to parse <c>/api/actions/{name}</c>.</summary>
    internal static bool TryParseAction(string path, out string actionName)
    {
        actionName = "";

        if (!path.StartsWith(ActionsPrefix, StringComparison.Ordinal))
            return false;

        var slice = path.AsSpan(ActionsPrefix.Length);

        if (slice.IsEmpty || slice.Contains('/'))
            return false;

        actionName = Uri.UnescapeDataString(slice.ToString());
        return actionName.Length > 0;
    }

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/sections/{name}</c>.</summary>
    internal static bool TryParseScopeSectionDetail(string path, out long scopeId, out string sectionName) =>
        TryParseScopeChild(path, SectionsSegment, out scopeId, out sectionName);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/ents/{entId}</c>.</summary>
    internal static bool TryParseScopeEntDetail(string path, out long scopeId, out string entId) =>
        TryParseScopeChild(path, EntsSegment, out scopeId, out entId);

    /// <summary>Attempts to parse <c>/api/scopes/{scopeId}/ents/{entId}/components/{componentName}</c>.</summary>
    internal static bool TryParseScopeEntComponent(
        string path,
        out long scopeId,
        out string entId,
        out string componentName)
    {
        scopeId = 0;
        entId = "";
        componentName = "";

        if (!path.StartsWith(ScopesPrefix, StringComparison.Ordinal))
            return false;

        var remainder = path.AsSpan(ScopesPrefix.Length);
        var entsIndex = remainder.IndexOf(EntsSegment, StringComparison.Ordinal);

        if (entsIndex <= 0 || !long.TryParse(remainder[..entsIndex], out scopeId) || scopeId <= 0)
            return false;

        var afterEnts = remainder[(entsIndex + EntsSegment.Length)..];
        var compIndex = afterEnts.IndexOf(ComponentsSegment, StringComparison.Ordinal);

        if (compIndex <= 0)
            return false;

        var entSlice = afterEnts[..compIndex];
        var compSlice = afterEnts[(compIndex + ComponentsSegment.Length)..];

        if (entSlice.IsEmpty || entSlice.Contains('/') || compSlice.IsEmpty || compSlice.Contains('/'))
            return false;

        entId = Uri.UnescapeDataString(entSlice.ToString());
        componentName = Uri.UnescapeDataString(compSlice.ToString());
        return entId.Length > 0 && componentName.Length > 0;
    }

    private static bool TryParseScopeChild(string path, string segment, out long scopeId, out string child)
    {
        scopeId = 0;
        child = "";

        if (!path.StartsWith(ScopesPrefix, StringComparison.Ordinal))
            return false;

        var remainder = path.AsSpan(ScopesPrefix.Length);
        var segmentIndex = remainder.IndexOf(segment, StringComparison.Ordinal);

        if (segmentIndex <= 0 || !long.TryParse(remainder[..segmentIndex], out scopeId) || scopeId <= 0)
            return false;

        var slice = remainder[(segmentIndex + segment.Length)..];

        if (slice.IsEmpty || slice.Contains('/'))
            return false;

        child = Uri.UnescapeDataString(slice.ToString());
        return child.Length > 0;
    }

    private static bool TryParseScopeSuffix(string path, string suffix, out long scopeId)
    {
        if (path.StartsWith(ScopesPrefix, StringComparison.Ordinal) && path.EndsWith(suffix, StringComparison.Ordinal))
        {
            var idSlice = path.AsSpan(ScopesPrefix.Length, path.Length - ScopesPrefix.Length - suffix.Length);
            return long.TryParse(idSlice, out scopeId) && scopeId > 0;
        }

        scopeId = 0;
        return false;
    }
}
