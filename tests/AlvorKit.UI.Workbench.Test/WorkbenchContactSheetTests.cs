namespace AlvorKit;

/// <summary>Verifies pure managed RGBA + <c>BigGustave</c> PNG stitching in <see cref="WorkbenchContactSheet"/>.</summary>
[TestClass]
public class WorkbenchContactSheetTests
{
    /// <summary>Stitches PASS, WARN, and FAIL tiles into a PNG and verifies decoded dimensions, badges, and borders.</summary>
    [TestMethod]
    public void ContactSheetStitchesTilesWithPassWarnFailHeadersAndDecodesViaBigGustave()
    {
        var passRgba = CreateSolidRgba(320, 180, 40, 80, 140);
        var warnRgba = CreateSolidRgba(320, 180, 60, 70, 50);
        var failRgba = CreateSolidRgba(320, 180, 90, 40, 60);

        WorkbenchTileCapture[] tiles =
        [
            new("Gallery/MainMenu", "1280x720@1.0", 320, 180, passRgba, 0, 0, 14.2),
            new("NewWorld/Setup", "1600x900@1.0", 320, 180, warnRgba, 0, 1, 18.5),
            new("WorldGen/Error", "1920x1080@1.5", 320, 180, failRgba, 2, 0, 22.1),
        ];

        var pngBytes = WorkbenchContactSheet.ComposePng(tiles, 2, 320);
        Assert.IsTrue(pngBytes.Length > 0);

        var decoded = BigGustave.Png.Open(pngBytes);
        // 2 cols x 2 rows: tileW = 320 + 4 = 324; tileH = 32 + 180 + 4 = 216;
        // totalW = 32 + 2*324 + 16 = 696; totalH = 32 + 2*216 + 16 = 480.
        Assert.AreEqual(696, decoded.Width);
        Assert.AreEqual(480, decoded.Height);

        // Verify red border around tile index 2 (row 1, col 0 => x=16, y=16+216+16=248).
        var failBorder = decoded.GetPixel(16, 248);
        Assert.IsTrue(failBorder.R > 180);
        Assert.IsTrue(failBorder.G < 90);

        // Verify non-empty header text pixels in top-left tile header (y in 18..50).
        var brightHeaderPixels = 0;
        var greenBadgePixels = 0;

        for (var y = 18; y < 50; y++)
        {
            for (var x = 18; x < 338; x++)
            {
                var p = decoded.GetPixel(x, y);

                if (p.R > 200 && p.G > 200 && p.B > 200)
                    brightHeaderPixels++;

                if (p.G > 100 && p.G > p.R + 50 && p.G > p.B + 20)
                    greenBadgePixels++;
            }
        }

        Assert.IsTrue(brightHeaderPixels > 40, "Expected crisp bitmap header text pixels.");
        Assert.IsTrue(greenBadgePixels > 100, "Expected green PASS pill badge pixels.");

        // Verify tile 0 body pixel matches source RGB (40, 80, 140).
        var bodyPixel = decoded.GetPixel(18 + 160, 18 + 32 + 90);
        Assert.AreEqual((byte)40, bodyPixel.R);
        Assert.AreEqual((byte)80, bodyPixel.G);
        Assert.AreEqual((byte)140, bodyPixel.B);
    }

    /// <summary>Verifies <see cref="WorkbenchAuditAnnotator"/> draws red/amber diagnostic boxes and tags onto RGBA copies.</summary>
    [TestMethod]
    public void AuditAnnotatorDrawsErrorAndWarningOverlaysAndPreservesCleanBuffers()
    {
        var baseRgba = CreateSolidRgba(320, 180, 20, 24, 30);
        var cleanReport = new BridgeUiAuditReport("320x180@1.0", "Demo/Clean", 0, 0, 4, []);
        var cleanOut = WorkbenchAuditAnnotator.Annotate(baseRgba, 320, 180, cleanReport);
        CollectionAssert.AreEqual(baseRgba, cleanOut);

        var diagReport = new BridgeUiAuditReport(
            "320x180@1.0",
            "Demo/Broken",
            1,
            1,
            4,
            [
                new(
                    BridgeUiAuditCode.ParentOverflow,
                    BridgeUiAuditSeverity.Error,
                    "Default/card/child",
                    "child",
                    1,
                    new(200, 30),
                    new(120, 30),
                    [40f, 50f, 120f, 30f],
                    [40f, 50f, 120f, 30f]),
                new(
                    BridgeUiAuditCode.ZeroSizeDrawable,
                    BridgeUiAuditSeverity.Warning,
                    "Default/dot",
                    "dot",
                    2,
                    new(0, 0),
                    new(120, 30),
                    [200f, 100f, 0f, 0f],
                    [200f, 100f, 0f, 0f]),
            ]);

        var annotated = WorkbenchAuditAnnotator.Annotate(baseRgba, 320, 180, diagReport);
        var errPixelIdx = (50 * 320 + 40) * 4;
        Assert.IsTrue(annotated[errPixelIdx] > 200, "Expected red error box border pixel.");
        Assert.IsTrue(annotated[errPixelIdx + 1] < 90);

        var warnPixelIdx = (100 * 320 + 200) * 4;
        Assert.IsTrue(annotated[warnPixelIdx] > 200, "Expected amber warning marker on zero-size rect.");
        Assert.IsTrue(annotated[warnPixelIdx + 1] > 140);
    }

    private static byte[] CreateSolidRgba(int width, int height, byte r, byte g, byte b)
    {
        var rgba = new byte[width * height * 4];

        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = r;
            rgba[i + 1] = g;
            rgba[i + 2] = b;
            rgba[i + 3] = 255;
        }

        return rgba;
    }
}
