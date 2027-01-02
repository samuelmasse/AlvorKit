namespace AlvorKit;

/// <summary>Audits live <see cref="UiRuntime"/> trees for layout, typography, glyph, overlap, and focusability defects.</summary>
/// <param name="storyProvider">Optional provider supplying the active workbench story label for audit reports.</param>
public class BridgeEngineUiAuditor(Func<string>? storyProvider) : IBridgeUiAuditor
{
    private const int MaxPathLabelLength = 24;

    /// <summary>Creates a UI auditor with no active workbench story provider.</summary>
    public BridgeEngineUiAuditor() : this(null) { }

    /// <inheritdoc />
    public bool TryAuditUi(InjectorScope scope, out BridgeUiAuditReport report)
    {
        var ui = FindUiRuntime(scope);

        if (ui == null)
        {
            report = null!;
            return false;
        }

        var story = storyProvider != null ? (storyProvider() ?? "") : "";
        report = Audit(ui, story);
        return true;
    }

    /// <summary>Audits every active UI surface in <paramref name="ui"/> with an empty story label.</summary>
    public static BridgeUiAuditReport Audit(UiRuntime ui) => Audit(ui, "");

    /// <summary>Audits every active UI surface in <paramref name="ui"/> and tags the report with <paramref name="story"/>.</summary>
    public static BridgeUiAuditReport Audit(UiRuntime ui, string story)
    {
        ArgumentNullException.ThrowIfNull(ui);
        List<BridgeUiAuditDiagnostic> diagnostics = [];
        var nodeCount = 0;
        var surfaces = ui.Surfaces.Span;
        var viewportSummary = FormatViewport(ui.Default);

        for (var i = 0; i < surfaces.Length; i++)
        {
            var surface = surfaces[i];

            if (!surface.Root.IsAlive)
                continue;

            AuditSurfaceCore(ui, surface, false, diagnostics, ref nodeCount);
        }

        return FinalizeReport(viewportSummary, story, nodeCount, diagnostics);
    }

    /// <summary>Audits a single <paramref name="surface"/> owned by <paramref name="ui"/>.</summary>
    public static BridgeUiAuditReport AuditSurface(UiRuntime ui, UiSurface surface, string story) =>
        AuditSurface(ui, surface, story, false);

    /// <summary>Audits a single <paramref name="surface"/> owned by <paramref name="ui"/> with optional no-scroll enforcement.</summary>
    public static BridgeUiAuditReport AuditSurface(
        UiRuntime ui,
        UiSurface surface,
        string story,
        bool expectNoScrollOverflow)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(surface);
        List<BridgeUiAuditDiagnostic> diagnostics = [];
        var nodeCount = 0;

        if (surface.Root.IsAlive)
            AuditSurfaceCore(ui, surface, expectNoScrollOverflow, diagnostics, ref nodeCount);

        return FinalizeReport(FormatViewport(surface), story, nodeCount, diagnostics);
    }

    private static void AuditSurfaceCore(
        UiRuntime ui,
        UiSurface surface,
        bool expectNoScrollOverflow,
        List<BridgeUiAuditDiagnostic> diagnostics,
        ref int nodeCount)
    {
        var viewport = surface.CurrentViewport;
        var scale = surface.CurrentScale;
        var surfaceSize = surface.Size;
        var name = surface == ui.Default ? "Default" : $"Order {surface.Order:0.##}";
        var ctx = new SurfaceAuditContext(ui, viewport, scale, surfaceSize, name, expectNoScrollOverflow, diagnostics, []);
        var rootInfo = CreateNodeInfo(surface.Root, 0, name, viewport.Min, scale);

        Traverse(in ctx, in rootInfo, null, false, ref nodeCount);
    }

    private static void Traverse(
        in SurfaceAuditContext ctx,
        in BridgeEngineUiAuditNode node,
        in BridgeEngineUiAuditNode? parent,
        bool insideScrollable,
        ref int nodeCount)
    {
        if (!node.Ent.IsAlive || !ctx.Visited.Add(node.Ent) || IsDisabled(node.Ent))
            return;

        nodeCount++;

        if (parent is { } parentInfo)
        {
            BridgeEngineUiAuditChecks.CheckParentOverflow(in node, in parentInfo, ctx.ExpectNoScrollOverflow, ctx.Diagnostics);
            BridgeEngineUiAuditChecks.CheckRelativePlusFixed(in node, in parentInfo, ctx.Diagnostics);
        }

        BridgeEngineUiTextChecks.CheckTextAndGlyphs(ctx.Ui, ctx.Scale, in node, in parent, ctx.Diagnostics);
        BridgeEngineUiAuditChecks.CheckZeroSizeDrawable(
            in node, parent is { } p ? p.Rect.Size : ctx.SurfaceSize, ctx.Diagnostics);
        BridgeEngineUiAuditChecks.CheckOffscreenFocusable(
            in node, insideScrollable, ctx.Viewport, ctx.SurfaceSize, ctx.Diagnostics);

        if (!node.Ent.HasNodesR)
            return;

        var childSpan = node.Ent.NodesR.Span;

        if (childSpan.IsEmpty)
            return;

        var childInsideScroll = insideScrollable || node.Scrollable;
        List<BridgeEngineUiAuditNode>? floatingPlaques = null;
        var ordinal = 0;

        for (var i = 0; i < childSpan.Length; i++)
        {
            var childEnt = (Ent)childSpan[i];

            if (!childEnt.IsAlive || IsDisabled(childEnt))
                continue;

            var childPath = BuildChildPath(node.Path, childEnt, ordinal++);
            var childInfo = CreateNodeInfo(childEnt, node.Depth + 1, childPath, ctx.Viewport.Min, ctx.Scale);

            if (BridgeEngineUiAuditChecks.IsFloatingPlaque(in childInfo, in node, ctx.SurfaceSize))
            {
                floatingPlaques ??= [];
                floatingPlaques.Add(childInfo);
            }

            Traverse(in ctx, in childInfo, node, childInsideScroll, ref nodeCount);
        }

        if (floatingPlaques != null && floatingPlaques.Count > 1)
            BridgeEngineUiAuditChecks.CheckFloatingCollisions(floatingPlaques, ctx.Diagnostics);
    }

    private static BridgeEngineUiAuditNode CreateNodeInfo(
        Ent ent,
        int depth,
        string path,
        Vec2 viewportMin,
        float scale)
    {
        var pos = ent.HasPositionR ? ent.PositionR : Vec2.Zero;
        var size = ent.HasSizeR ? ent.SizeR : Vec2.Zero;
        var rect = new Box2(pos, pos + size);
        var screenMin = viewportMin + pos * scale;
        var screenRect = new Box2(screenMin, screenMin + size * scale);
        var floating = ent.HasIsFloatingFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsFloatingFV.Resolve(), false);
        var isScrollFlag = ent.HasIsScrollableFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsScrollableFV.Resolve(), false);
        var scrollable = isScrollFlag && (ent.HasOnScrollFV || ent.HasInnerScrollOffsetFV);
        var noScrollOverflow = ent.HasNoScrollOverflowFV
            && BridgeEngineUiDescriber.ResolveSafe(() => ent.NoScrollOverflowFV.Resolve(), false);
        var uiKey = BridgeEngineUiView.ReadUiKey(ent);
        return new(ent, depth, path, uiKey, rect, screenRect, floating, scrollable, noScrollOverflow);
    }

    private static string BuildChildPath(string parentPath, Ent child, int ordinal)
    {
        var uiKey = BridgeEngineUiView.ReadUiKey(child);

        if (!string.IsNullOrEmpty(uiKey))
            return $"{parentPath}/{uiKey}";

        BridgeEngineUiDescriber.ClassifyNode(child, false, null, out var kind, out var label, out _, out _, out _, out _, out _);
        var sanitized = label.Replace('/', '|').Trim();

        if (sanitized.Length > MaxPathLabelLength)
            sanitized = sanitized[..(MaxPathLabelLength - 1)] + "…";

        var segment = string.IsNullOrEmpty(sanitized) || sanitized.Equals(kind, StringComparison.Ordinal)
            ? $"{kind}[{ordinal}]"
            : $"{kind}({sanitized})[{ordinal}]";
        return $"{parentPath}/{segment}";
    }

    private static BridgeUiAuditReport FinalizeReport(
        string viewport,
        string story,
        int nodeCount,
        List<BridgeUiAuditDiagnostic> diagnostics)
    {
        var errors = 0;
        var warnings = 0;

        for (var i = 0; i < diagnostics.Count; i++)
        {
            if (diagnostics[i].Severity.Equals(BridgeUiAuditSeverity.Error, StringComparison.Ordinal))
                errors++;
            else warnings++;
        }

        return new(viewport, story ?? "", errors, warnings, nodeCount, [.. diagnostics]);
    }

    private static string FormatViewport(UiSurface surface)
    {
        var vp = surface.CurrentViewport;
        var width = (int)MathF.Round(vp.Size.X);
        var height = (int)MathF.Round(vp.Size.Y);
        var scale = surface.CurrentScale;
        return string.Format(CultureInfo.InvariantCulture, "{0}x{1}@{2:0.0##}", width, height, scale);
    }

    private static bool IsDisabled(Ent ent) =>
        (ent.HasIsDisabledFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsDisabledFV.Resolve(), false))
        || (ent.HasIsDeletedFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsDeletedFV.Resolve(), false));

    private static UiRuntime? FindUiRuntime(InjectorScope scope)
    {
        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is UiRuntime ui)
                return ui;
        }

        return null;
    }

    private readonly record struct SurfaceAuditContext(
        UiRuntime Ui,
        Box2 Viewport,
        float Scale,
        Vec2 SurfaceSize,
        string RootName,
        bool ExpectNoScrollOverflow,
        List<BridgeUiAuditDiagnostic> Diagnostics,
        HashSet<Ent> Visited);
}
