namespace AlvorKit;

/// <summary>Geometric, overlap, zero-size, list-sizing, and offscreen-focusability checks for UI auditing.</summary>
internal static class BridgeEngineUiAuditChecks
{
    private const float ParentOverflowErrorTolerance = 1.5f;
    private const float ParentOverflowWarnTolerance = 0.75f;
    private const float FloatingOverlapThreshold = 1.0f;
    private const float MinDrawableSize = 0.5f;
    private const float MinPlaqueExtent = 2.0f;
    private const float ScrimCoverageMargin = 2.0f;
    private const float RelativeSizeThreshold = 0.01f;
    private const float FixedSizeThreshold = 0.5f;

    /// <summary>Rule 1 &amp; 9: Checks child overflow against non-scrollable parents and no-scroll forms.</summary>
    internal static void CheckParentOverflow(
        in BridgeEngineUiAuditNode node,
        in BridgeEngineUiAuditNode parent,
        bool expectNoScrollOverflow,
        List<BridgeUiAuditDiagnostic> output)
    {
        if (node.Floating)
            return;

        var leftOverflow = parent.Rect.Min.X - node.Rect.Min.X;
        var rightOverflow = node.Rect.Max.X - parent.Rect.Max.X;
        var topOverflow = parent.Rect.Min.Y - node.Rect.Min.Y;
        var bottomOverflow = node.Rect.Max.Y - parent.Rect.Max.Y;
        var maxOverflow = MathF.Max(MathF.Max(leftOverflow, rightOverflow), MathF.Max(topOverflow, bottomOverflow));

        if (parent.Scrollable)
        {
            if ((expectNoScrollOverflow || parent.NoScrollOverflow) && maxOverflow > ParentOverflowErrorTolerance)
            {
                output.Add(BuildDiagnostic(
                    BridgeUiAuditCode.UnexpectedScroll,
                    BridgeUiAuditSeverity.Error,
                    in node,
                    new(node.Rect.Size.X, node.Rect.Size.Y),
                    new(parent.Rect.Size.X, parent.Rect.Size.Y)));
            }

            return;
        }

        if (maxOverflow > ParentOverflowErrorTolerance)
        {
            output.Add(BuildDiagnostic(
                BridgeUiAuditCode.ParentOverflow,
                BridgeUiAuditSeverity.Error,
                in node,
                new(node.Rect.Size.X, node.Rect.Size.Y),
                new(parent.Rect.Size.X, parent.Rect.Size.Y)));
        }
        else if (maxOverflow > ParentOverflowWarnTolerance)
        {
            output.Add(BuildDiagnostic(
                BridgeUiAuditCode.ParentOverflow,
                BridgeUiAuditSeverity.Warning,
                in node,
                new(node.Rect.Size.X, node.Rect.Size.Y),
                new(parent.Rect.Size.X, parent.Rect.Size.Y)));
        }
    }

    /// <summary>Rule 5: Checks whether any pair of visible floating sibling plaques intersect in screen space.</summary>
    internal static void CheckFloatingCollisions(List<BridgeEngineUiAuditNode> plaques, List<BridgeUiAuditDiagnostic> output)
    {
        for (var i = 0; i < plaques.Count; i++)
        {
            var first = plaques[i];

            for (var j = i + 1; j < plaques.Count; j++)
            {
                var second = plaques[j];
                var a = first.ScreenRect;
                var b = second.ScreenRect;
                var overlapX = MathF.Min(a.Max.X, b.Max.X) - MathF.Max(a.Min.X, b.Min.X);
                var overlapY = MathF.Min(a.Max.Y, b.Max.Y) - MathF.Max(a.Min.Y, b.Min.Y);

                if (overlapX > FloatingOverlapThreshold && overlapY > FloatingOverlapThreshold)
                {
                    output.Add(BuildDiagnostic(
                        BridgeUiAuditCode.FloatingCollision,
                        BridgeUiAuditSeverity.Error,
                        in second,
                        new(overlapX, overlapY),
                        new(b.Size.X, b.Size.Y)));
                }
            }
        }
    }

    /// <summary>Rule 6: Checks whether a visible drawable node resolves to degenerate width or height.</summary>
    internal static void CheckZeroSizeDrawable(
        in BridgeEngineUiAuditNode node,
        Vec2 availableSize,
        List<BridgeUiAuditDiagnostic> output)
    {
        if (node.Rect.Size.X > MinDrawableSize && node.Rect.Size.Y > MinDrawableSize)
            return;

        if (!IsDrawable(node.Ent))
            return;

        output.Add(BuildDiagnostic(
            BridgeUiAuditCode.ZeroSizeDrawable,
            BridgeUiAuditSeverity.Warning,
            in node,
            new(node.Rect.Size.X, node.Rect.Size.Y),
            new(availableSize.X, availableSize.Y)));
    }

    /// <summary>Rule 7: Checks whether a list child combines positive relative and positive fixed size on the list axis.</summary>
    internal static void CheckRelativePlusFixed(
        in BridgeEngineUiAuditNode node,
        in BridgeEngineUiAuditNode parent,
        List<BridgeUiAuditDiagnostic> output)
    {
        if (node.Floating)
            return;

        var ent = node.Ent;
        var parentEnt = parent.Ent;
        var layout = parentEnt.HasInnerLayoutFV
            ? BridgeEngineUiDescriber.ResolveSafe(() => parentEnt.InnerLayoutFV.Resolve(), InnerLayout.Board)
            : InnerLayout.Board;

        if (layout != InnerLayout.HorizontalList && layout != InnerLayout.VerticalList)
            return;

        var fixedSize = ent.HasSizeFV ? BridgeEngineUiDescriber.ResolveSafe(() => ent.SizeFV.Resolve(), Vec2.Zero) : Vec2.Zero;
        var rel = ent.HasSizeRelativeFV
            ? (BridgeEngineUiDescriber.ResolveSafe(() => ent.SizeRelativeFV.Resolve(), (Vec2?)null) ?? Vec2.One)
            : Vec2.One;
        var badX = layout == InnerLayout.HorizontalList && rel.X > RelativeSizeThreshold && fixedSize.X > FixedSizeThreshold;
        var badY = layout == InnerLayout.VerticalList && rel.Y > RelativeSizeThreshold && fixedSize.Y > FixedSizeThreshold;

        if (badX || badY)
        {
            output.Add(BuildDiagnostic(
                BridgeUiAuditCode.RelativePlusFixed,
                BridgeUiAuditSeverity.Warning,
                in node,
                new(node.Rect.Size.X, node.Rect.Size.Y),
                new(parent.Rect.Size.X, parent.Rect.Size.Y)));
        }
    }

    /// <summary>Rule 8: Checks whether an enabled keyboard-focusable node sits completely outside the viewport.</summary>
    internal static void CheckOffscreenFocusable(
        in BridgeEngineUiAuditNode node,
        bool insideScrollable,
        Box2 viewport,
        Vec2 logicalViewportSize,
        List<BridgeUiAuditDiagnostic> output)
    {
        if (insideScrollable)
            return;

        var ent = node.Ent;
        var focusable = ent.HasIsFocusableFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsFocusableFV.Resolve(), false);

        if (!focusable)
            return;

        var disabled = ent.HasIsInputDisabledFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.IsInputDisabledFV.Resolve(), false);

        if (disabled)
            return;

        var sr = node.ScreenRect;
        var outsideX = sr.Max.X <= viewport.Min.X || sr.Min.X >= viewport.Max.X;
        var outsideY = sr.Max.Y <= viewport.Min.Y || sr.Min.Y >= viewport.Max.Y;

        if (outsideX || outsideY)
        {
            output.Add(BuildDiagnostic(
                BridgeUiAuditCode.OffscreenFocusable,
                BridgeUiAuditSeverity.Warning,
                in node,
                new(node.Rect.Size.X, node.Rect.Size.Y),
                new(logicalViewportSize.X, logicalViewportSize.Y)));
        }
    }

    /// <summary>Returns whether a floating sibling qualifies as a plaque for collision auditing rather than a scrim or chrome.</summary>
    internal static bool IsFloatingPlaque(
        in BridgeEngineUiAuditNode child,
        in BridgeEngineUiAuditNode parent,
        Vec2 surfaceSize)
    {
        if (!child.Floating || child.Rect.Size.X <= MinPlaqueExtent || child.Rect.Size.Y <= MinPlaqueExtent)
            return false;

        var childSize = child.Rect.Size;
        var fillsSurfaceX = childSize.X >= surfaceSize.X - ScrimCoverageMargin;
        var fillsSurfaceY = childSize.Y >= surfaceSize.Y - ScrimCoverageMargin;

        if (fillsSurfaceX && fillsSurfaceY)
            return false;

        var ent = child.Ent;

        if (ent.HasSizeRelativeFV)
        {
            var rel = BridgeEngineUiDescriber.ResolveSafe(() => ent.SizeRelativeFV.Resolve(), (Vec2?)null);
            var fixedSize = ent.HasSizeFV
                ? BridgeEngineUiDescriber.ResolveSafe(() => ent.SizeFV.Resolve(), Vec2.Zero)
                : Vec2.Zero;

            if (rel is { X: >= 0.99f, Y: >= 0.99f } && fixedSize == Vec2.Zero)
                return false;
        }

        var parentSize = parent.Rect.Size;
        var fillsParentX = childSize.X >= parentSize.X - ScrimCoverageMargin;
        var fillsParentY = childSize.Y >= parentSize.Y - ScrimCoverageMargin;

        if (parent.Depth > 0 && fillsParentX && fillsParentY)
            return false;

        var hasColor = ent.HasColorFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.ColorFV.Resolve(), Vec4.Zero).W > 0.01f;
        var hasTexture = ent.HasTextureFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.TextureFV.Resolve(), null) != null;
        var hasDraw = ent.HasOnDrawFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.OnDrawFV.Resolve(), null) != null;
        var hasChildren = ent.HasNodesR && ent.NodesR.Length > 0;
        return hasColor || hasTexture || hasDraw || hasChildren;
    }

    /// <summary>Builds a wire <see cref="BridgeUiAuditDiagnostic"/> record for <paramref name="node"/>.</summary>
    internal static BridgeUiAuditDiagnostic BuildDiagnostic(
        string code,
        string severity,
        in BridgeEngineUiAuditNode node,
        BridgeUiAuditSize? measured,
        BridgeUiAuditSize? available) =>
        new(
            code,
            severity,
            node.Path,
            node.UiKey,
            node.ReadEntId(),
            measured,
            available,
            [node.Rect.Min.X, node.Rect.Min.Y, node.Rect.Size.X, node.Rect.Size.Y],
            [node.ScreenRect.Min.X, node.ScreenRect.Min.Y, node.ScreenRect.Size.X, node.ScreenRect.Size.Y]);

    private static bool IsDrawable(Ent ent)
    {
        if (ent.HasOnDrawFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.OnDrawFV.Resolve(), null) != null)
            return true;

        if (ent.HasTextureFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.TextureFV.Resolve(), null) != null)
            return true;

        if (ent.HasColorFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.ColorFV.Resolve(), Vec4.Zero).W > 0.01f)
            return true;

        if (!ent.HasTextFV || BridgeEngineUiTextChecks.IsExplicitlyTransparentText(ent))
            return false;

        return !string.IsNullOrEmpty(BridgeEngineUiTextChecks.ResolveRawText(ent));
    }
}
