namespace AlvorKit;

/// <summary>Text clipping (X/Y) and missing-glyph checks for <see cref="BridgeEngineUiAuditor"/>.</summary>
internal static class BridgeEngineUiTextChecks
{
    private const float TextClipXTolerance = 1.5f;
    private const float TextClipYTolerance = 2.0f;

    /// <summary>Rules 2, 3, and 4: Checks single-line X clipping, line-height Y clipping, and missing glyphs.</summary>
    internal static void CheckTextAndGlyphs(
        UiRuntime ui,
        float scale,
        in BridgeEngineUiAuditNode node,
        in BridgeEngineUiAuditNode? parent,
        List<BridgeUiAuditDiagnostic> output)
    {
        var ent = node.Ent;
        var emittedMissingGlyph = false;

        if (ent.HasTextFV && ent.HasFontFV && !IsExplicitlyTransparentText(ent))
        {
            var font = BridgeEngineUiDescriber.ResolveSafe(() => ent.FontFV.Resolve(), null);
            var rawSize = ent.HasFontSizeFV ? BridgeEngineUiDescriber.ResolveSafe(() => ent.FontSizeFV.Resolve(), 0) : 0;
            var fontSizePx = (int)(rawSize * scale);
            var text = ResolveRawText(ent);

            if (font != null && fontSizePx > 0 && !string.IsNullOrEmpty(text))
                CheckResolvedText(ui, scale, font, fontSizePx, text, in node, in parent, output, out emittedMissingGlyph);
        }

        if (!emittedMissingGlyph && BridgeEngineUiGlyphInspector.HasMissingRichTextGlyph(ent, scale))
        {
            output.Add(BridgeEngineUiAuditChecks.BuildDiagnostic(
                BridgeUiAuditCode.MissingGlyph, BridgeUiAuditSeverity.Error, in node, null, null));
        }
    }

    /// <summary>Returns whether <paramref name="ent"/> sets an explicit zero-alpha text color.</summary>
    internal static bool IsExplicitlyTransparentText(Ent ent) =>
        ent.HasTextColorFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.TextColorFV.Resolve(), Vec4.One).W <= 0.0001f;

    /// <summary>Resolves raw <c>TextFV</c> text safely, returning null when empty or throwing.</summary>
    internal static string? ResolveRawText(Ent ent)
    {
        try
        {
            var span = ent.TextFV.Resolve();
            return span.IsEmpty ? null : span.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static void CheckResolvedText(
        UiRuntime ui,
        float scale,
        Font font,
        int fontSizePx,
        string text,
        in BridgeEngineUiAuditNode node,
        in BridgeEngineUiAuditNode? parent,
        List<BridgeUiAuditDiagnostic> output,
        out bool emittedMissingGlyph)
    {
        var ent = node.Ent;
        emittedMissingGlyph = false;
        var sizedFont = font.Size(fontSizePx);
        var glyphSnap = ent.HasTextGlyphAlignmentSnapFV
            ? BridgeEngineUiDescriber.ResolveSafe(() => ent.TextGlyphAlignmentSnapFV.Resolve(), 0f) * scale
            : 0f;
        var pad = ResolveTextPadding(ent);
        var availW = node.Rect.Size.X - pad.X - pad.Z;
        var availH = node.Rect.Size.Y - pad.Y - pad.W;
        var lineHeight = sizedFont.Metrics.Height / scale;
        var wrap = ent.HasTextWrapFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.TextWrapFV.Resolve(), false);
        var multiLine = wrap || text.Contains('\n', StringComparison.Ordinal);

        if (!node.Scrollable && !multiLine && !IsEditableTextInput(ui, ent, parent?.Ent))
        {
            var measuredW = ui.Sprites.Measure(sizedFont, text, glyphSnap) / scale;

            if (measuredW > availW + TextClipXTolerance)
            {
                output.Add(BridgeEngineUiAuditChecks.BuildDiagnostic(
                    BridgeUiAuditCode.TextClippedX,
                    BridgeUiAuditSeverity.Error,
                    in node,
                    new(measuredW, lineHeight),
                    new(MathF.Max(0f, availW), MathF.Max(0f, availH))));
            }
        }

        if (!node.Scrollable && lineHeight > availH + TextClipYTolerance)
        {
            var measuredW = ui.Sprites.Measure(sizedFont, text, glyphSnap) / scale;
            output.Add(BridgeEngineUiAuditChecks.BuildDiagnostic(
                BridgeUiAuditCode.TextClippedY,
                BridgeUiAuditSeverity.Error,
                in node,
                new(measuredW, lineHeight),
                new(MathF.Max(0f, availW), MathF.Max(0f, availH))));
        }

        if (BridgeEngineUiGlyphInspector.HasMissingGlyph(font, fontSizePx, text))
        {
            output.Add(BridgeEngineUiAuditChecks.BuildDiagnostic(
                BridgeUiAuditCode.MissingGlyph, BridgeUiAuditSeverity.Error, in node, null, null));
            emittedMissingGlyph = true;
        }
    }

    private static Vec4 ResolveTextPadding(Ent ent)
    {
        var fontPad = ent.HasFontPaddingFV ? BridgeEngineUiDescriber.ResolveSafe(() => ent.FontPaddingFV.Resolve(), Vec4.Zero) : Vec4.Zero;
        var textPad = ent.HasTextPaddingFV ? BridgeEngineUiDescriber.ResolveSafe(() => ent.TextPaddingFV.Resolve(), Vec4.Zero) : Vec4.Zero;
        var nodePad = ent.HasPaddingR ? ent.PaddingR : Vec4.Zero;
        return fontPad + textPad + nodePad;
    }

    private static bool IsEditableTextInput(UiRuntime ui, Ent node, Ent? parent)
    {
        if (HasTextCursor(node) || (parent is { } p && HasTextCursor(p)))
            return true;

        var focused = (Ent)ui.Focus.Focused;
        return ui.Focus.IsEditingText && (focused == node || (parent is { } par && focused == par));
    }

    private static bool HasTextCursor(Ent ent) =>
        ent.HasCursorFV && BridgeEngineUiDescriber.ResolveSafe(() => ent.CursorFV.Resolve(), (CursorShape?)null) == CursorShape.Text;
}
