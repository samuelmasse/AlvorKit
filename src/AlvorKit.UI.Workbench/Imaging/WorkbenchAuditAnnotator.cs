namespace AlvorKit;

/// <summary>Draws audit bounding boxes and compact diagnostic tags onto captured RGBA buffers for visual triage.</summary>
public static class WorkbenchAuditAnnotator
{
    private const int BorderThickness = 2;
    private const int MinMarkerExtent = 8;
    private const int TagPaddingX = 4;
    private const int TagPaddingY = 2;

    private static readonly Vec4u8 ErrorBorder = new(235, 64, 64, 255);
    private static readonly Vec4u8 WarningBorder = new(230, 168, 30, 255);
    private static readonly Vec4u8 ErrorFill = new(235, 64, 64, 42);
    private static readonly Vec4u8 WarningFill = new(230, 168, 30, 38);
    private static readonly Vec4u8 TagBackground = new(18, 20, 26, 232);
    private static readonly Vec4u8 TagText = new(255, 255, 255, 255);

    /// <summary>Returns a copy of <paramref name="rgba"/> annotated with bounding boxes and labels for every diagnostic.</summary>
    public static byte[] Annotate(
        ReadOnlySpan<byte> rgba,
        int width,
        int height,
        BridgeUiAuditReport audit)
    {
        ArgumentNullException.ThrowIfNull(audit);

        if (width <= 0 || height <= 0 || rgba.Length < width * height * 4)
            throw new ArgumentException("Invalid RGBA buffer dimensions for audit annotation.", nameof(rgba));

        var copy = rgba.ToArray();

        if (audit.Diagnostics.Length == 0)
            return copy;

        for (var i = 0; i < audit.Diagnostics.Length; i++)
            DrawDiagnostic(copy, width, height, audit.Diagnostics[i]);

        return copy;
    }

    private static void DrawDiagnostic(Span<byte> canvas, int width, int height, BridgeUiAuditDiagnostic diag)
    {
        var rect = diag.ScreenRect.Length >= 4 ? diag.ScreenRect : diag.Rect;

        if (rect.Length < 4)
            return;

        var rawX = (int)MathF.Floor(rect[0]);
        var rawY = (int)MathF.Floor(rect[1]);
        var rawW = Math.Max(MinMarkerExtent, (int)MathF.Ceiling(rect[2]));
        var rawH = Math.Max(MinMarkerExtent, (int)MathF.Ceiling(rect[3]));

        var x0 = Math.Clamp(rawX, 0, Math.Max(0, width - 1));
        var y0 = Math.Clamp(rawY, 0, Math.Max(0, height - 1));
        var x1 = Math.Clamp(rawX + rawW, Math.Min(width, x0 + 1), width);
        var y1 = Math.Clamp(rawY + rawH, Math.Min(height, y0 + 1), height);
        var boxW = Math.Max(1, x1 - x0);
        var boxH = Math.Max(1, y1 - y0);

        var isError = diag.Severity.Equals(BridgeUiAuditSeverity.Error, StringComparison.OrdinalIgnoreCase);
        var border = isError ? ErrorBorder : WarningBorder;
        var fill = isError ? ErrorFill : WarningFill;

        BlendRect(canvas, width, height, x0, y0, boxW, boxH, fill);
        StrokeRect(canvas, width, height, x0, y0, boxW, boxH, BorderThickness, border);

        var label = FormatCompactCode(diag.Code);
        var textW = WorkbenchBitmapFont.MeasureWidth(label, 1);
        var tagW = textW + TagPaddingX * 2;
        var tagH = WorkbenchBitmapFont.GlyphHeight + TagPaddingY * 2;
        var tagX = Math.Clamp(x0, 0, Math.Max(0, width - tagW));
        var tagY = y0 >= tagH + 2 ? y0 - tagH - 1 : Math.Clamp(y0 + BorderThickness, 0, Math.Max(0, height - tagH));

        BlendRect(canvas, width, height, tagX, tagY, tagW, tagH, TagBackground);
        StrokeRect(canvas, width, height, tagX, tagY, tagW, tagH, 1, border);
        WorkbenchBitmapFont.DrawText(canvas, width, height, tagX + TagPaddingX, tagY + TagPaddingY, label, TagText, 1);
    }

    private static string FormatCompactCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return "ISSUE";

        return code.StartsWith("UI_", StringComparison.OrdinalIgnoreCase) ? code[3..] : code;
    }

    private static void StrokeRect(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int x,
        int y,
        int w,
        int h,
        int thickness,
        Vec4u8 color)
    {
        FillOpaque(canvas, canvasW, canvasH, x, y, w, thickness, color);
        FillOpaque(canvas, canvasW, canvasH, x, y + Math.Max(0, h - thickness), w, thickness, color);
        FillOpaque(canvas, canvasW, canvasH, x, y, thickness, h, color);
        FillOpaque(canvas, canvasW, canvasH, x + Math.Max(0, w - thickness), y, thickness, h, color);
    }

    private static void FillOpaque(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int x,
        int y,
        int w,
        int h,
        Vec4u8 color)
    {
        var x0 = Math.Max(0, x);
        var y0 = Math.Max(0, y);
        var x1 = Math.Min(canvasW, x + w);
        var y1 = Math.Min(canvasH, y + h);

        for (var py = y0; py < y1; py++)
        {
            var row = py * canvasW * 4;

            for (var px = x0; px < x1; px++)
            {
                var idx = row + px * 4;
                canvas[idx] = color.X;
                canvas[idx + 1] = color.Y;
                canvas[idx + 2] = color.Z;
                canvas[idx + 3] = 255;
            }
        }
    }

    private static void BlendRect(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int x,
        int y,
        int w,
        int h,
        Vec4u8 color)
    {
        var x0 = Math.Max(0, x);
        var y0 = Math.Max(0, y);
        var x1 = Math.Min(canvasW, x + w);
        var y1 = Math.Min(canvasH, y + h);
        var alpha = color.W;
        var inv = 255 - alpha;

        for (var py = y0; py < y1; py++)
        {
            var row = py * canvasW * 4;

            for (var px = x0; px < x1; px++)
            {
                var idx = row + px * 4;
                canvas[idx] = (byte)((color.X * alpha + canvas[idx] * inv) / 255);
                canvas[idx + 1] = (byte)((color.Y * alpha + canvas[idx + 1] * inv) / 255);
                canvas[idx + 2] = (byte)((color.Z * alpha + canvas[idx + 2] * inv) / 255);
                canvas[idx + 3] = 255;
            }
        }
    }
}
