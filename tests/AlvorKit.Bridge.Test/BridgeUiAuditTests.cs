namespace AlvorKit;

/// <summary>Verifies all 8 layout/typography/reachability UI audit rules and the <c>/ui/audit</c> HTTP endpoint.</summary>
[TestClass]
public class BridgeUiAuditTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies a well-formed UI tree with lists, text, wrapped text, scroll views, and scrims emits zero diagnostics.</summary>
    [TestMethod]
    public void ValidUiTreeProducesZeroDiagnostics()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root, out var panel)
            .SizeRelativeV((0, 0))
            .SizeV((400, 300))
            .OffsetV((40, 40))
            .ColorV((0.1f, 0.1f, 0.15f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .PaddingV((12, 12, 12, 12))
            .InnerSpacingV(8);

        UiSyntax.Node(panel)
            .SizeRelativeV((1, 0))
            .SizeV((0, 24))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Healthy Heading")
            .UiKeyV("heading");

        UiSyntax.Node(panel)
            .SizeRelativeV((1, 0))
            .SizeV((0, 48))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextWrapV(true)
            .TextV("This long paragraph wraps cleanly onto multiple lines inside the panel.");

        UiSyntax.Node(panel)
            .SizeRelativeV((1, 0))
            .SizeV((0, 24))
            .CursorV(CursorShape.Text)
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Editable text inputs can hold very long strings without clipping errors");

        UiSyntax.Node(panel, out var scrollBox)
            .SizeRelativeV((1, 0))
            .SizeV((0, 60))
            .IsScrollableV(true)
            .OnScrollF(static _ => { })
            .InnerLayoutV(InnerLayout.VerticalList);

        UiSyntax.Node(scrollBox)
            .SizeRelativeV((1, 0))
            .SizeV((0, 140))
            .OffsetV((0, 900))
            .IsFocusableV(true)
            .ColorV((0.2f, 0.2f, 0.25f, 1f));

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((1, 1))
            .ColorV((0f, 0f, 0f, 0.5f));

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((180, 80))
            .OffsetV((500, 40))
            .ColorV((0.2f, 0.25f, 0.3f, 1f));

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((180, 80))
            .OffsetV((720, 40))
            .ColorV((0.2f, 0.25f, 0.3f, 1f));

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime, "ValidStory");

        Assert.AreEqual("1280x720@1.0", report.Viewport);
        Assert.AreEqual("ValidStory", report.Story);
        Assert.AreEqual(0, report.ErrorCount, FormatDiagnostics(report));
        Assert.AreEqual(0, report.WarningCount, FormatDiagnostics(report));
        Assert.AreEqual(0, report.Diagnostics.Length);
        Assert.IsTrue(report.NodeCount >= 9);
    }

    /// <summary>Verifies rule 1 (<c>UI_PARENT_OVERFLOW</c>) fires for non-scrollable parents and skips scrollable parents.</summary>
    [TestMethod]
    public void ParentOverflowTriggersOnlyOnNonScrollableParent()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root, out var clippedParent)
            .SizeRelativeV((0, 0))
            .SizeV((120, 80))
            .OffsetV((20, 20));

        UiSyntax.Node(clippedParent)
            .SizeRelativeV((0, 0))
            .SizeV((200, 40))
            .UiKeyV("overflowing-child");

        UiSyntax.Node(root, out var scrollParent)
            .SizeRelativeV((0, 0))
            .SizeV((120, 80))
            .OffsetV((300, 20))
            .IsScrollableV(true)
            .OnScrollF(static _ => { });

        UiSyntax.Node(scrollParent)
            .SizeRelativeV((0, 0))
            .SizeV((200, 140))
            .UiKeyV("scroll-child");

        UiSyntax.Node(root, out var wheelBlocker)
            .SizeRelativeV((0, 0))
            .SizeV((120, 80))
            .OffsetV((520, 20))
            .IsScrollableV(true);

        UiSyntax.Node(wheelBlocker)
            .SizeRelativeV((0, 0))
            .SizeV((180, 40))
            .UiKeyV("blocker-overflow-child");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.ParentOverflow).ToArray();
        Assert.AreEqual(2, hits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Error, hits[0].Severity);
        Assert.AreEqual("overflowing-child", hits[0].UiKey);
        Assert.AreEqual("blocker-overflow-child", hits[1].UiKey);
        Assert.IsTrue(hits[0].EntId > 0);
        Assert.AreEqual(200f, hits[0].Measured!.Value.W, 0.1f);
        Assert.AreEqual(120f, hits[0].Available!.Value.W, 0.1f);
    }

    /// <summary>Verifies rule 2 (<c>UI_TEXT_CLIPPED_X</c>) catches cramped single-line text and skips wrapped/scrollable.</summary>
    [TestMethod]
    public void TextClippedXTriggersOnSingleLineOverflow()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((80, 24))
            .OffsetV((20, 20))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Very Long Button Label")
            .UiKeyV("cramped-label");

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((80, 24))
            .OffsetV((20, 60))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextWrapV(true)
            .TextV("Wrapped Long Label");

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((80, 24))
            .OffsetV((20, 100))
            .IsScrollableV(true)
            .OnScrollF(static _ => { })
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Scrollable Long Label");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.TextClippedX).ToArray();
        Assert.AreEqual(1, hits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Error, hits[0].Severity);
        Assert.AreEqual("cramped-label", hits[0].UiKey);
        Assert.IsTrue(hits[0].Measured!.Value.W > hits[0].Available!.Value.W);
    }

    /// <summary>Verifies rule 3 (<c>UI_TEXT_CLIPPED_Y</c>) fires when font line height exceeds node height plus tolerance.</summary>
    [TestMethod]
    public void TextClippedYTriggersWhenLineHeightExceedsContainerHeight()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((240, 10))
            .OffsetV((20, 20))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Short")
            .UiKeyV("squashed-text");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.TextClippedY).ToArray();
        Assert.AreEqual(1, hits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Error, hits[0].Severity);
        Assert.AreEqual("squashed-text", hits[0].UiKey);
        Assert.AreEqual(16f, hits[0].Measured!.Value.H, 0.1f);
        Assert.AreEqual(10f, hits[0].Available!.Value.H, 0.1f);
    }

    /// <summary>Verifies rule 4 (<c>UI_MISSING_GLYPH</c>) detects missing runes on plain <c>TextFV</c> and <c>UiRichText</c>.</summary>
    [TestMethod]
    public void MissingGlyphTriggersOnPlainTextAndRichText()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((240, 24))
            .OffsetV((20, 20))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Bad \u2603 glyph")
            .UiKeyV("plain-missing");

        UiSyntax.Node(root, out var richHost)
            .SizeRelativeV((0, 0))
            .SizeV((240, 60))
            .OffsetV((20, 60));

        var rich = new UiRichText(harness.Runtime);
        var handle = rich.Create(richHost, harness.Font, 16, Vec4.One, TextLineAlignment.Left, null);
        var richNode = handle.Root;
        richNode.UiKeyFV = "rich-missing";
        handle.SetSegments([UiRichTextSegment.Plain("Rich \u2603 text")]);

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.MissingGlyph).ToArray();
        Assert.AreEqual(2, hits.Length);
        Assert.IsTrue(hits.Any(static d => d.UiKey == "plain-missing" && d.Severity == BridgeUiAuditSeverity.Error));
        Assert.IsTrue(hits.Any(static d => d.UiKey == "rich-missing" && d.Severity == BridgeUiAuditSeverity.Error));
    }

    /// <summary>Verifies rule 5 (<c>UI_FLOATING_COLLISION</c>) fires when two floating sibling plaques overlap.</summary>
    [TestMethod]
    public void FloatingCollisionTriggersOnOverlappingSiblingPlaques()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((200, 100))
            .OffsetV((50, 50))
            .ColorV((0.2f, 0.2f, 0.25f, 1f))
            .UiKeyV("plaque-a");

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((200, 100))
            .OffsetV((150, 90))
            .ColorV((0.25f, 0.2f, 0.2f, 1f))
            .UiKeyV("plaque-b");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.FloatingCollision).ToArray();
        Assert.AreEqual(1, hits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Error, hits[0].Severity);
        Assert.AreEqual("plaque-b", hits[0].UiKey);
        Assert.AreEqual(100f, hits[0].Measured!.Value.W, 0.1f);
        Assert.AreEqual(60f, hits[0].Measured!.Value.H, 0.1f);
    }

    /// <summary>Verifies rule 6 (<c>UI_ZERO_SIZE_DRAWABLE</c>) warns when opaque or textured nodes collapse to zero size.</summary>
    [TestMethod]
    public void ZeroSizeDrawableTriggersWarning()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((0, 24))
            .OffsetV((20, 20))
            .ColorV((0.8f, 0.2f, 0.2f, 1f))
            .UiKeyV("collapsed-panel");

        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((24, 0))
            .OffsetV((60, 20))
            .TextureV(harness.Texture)
            .UiKeyV("collapsed-image");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.ZeroSizeDrawable).ToArray();
        Assert.AreEqual(2, hits.Length);
        Assert.IsTrue(hits.All(static d => d.Severity == BridgeUiAuditSeverity.Warning));
        Assert.IsTrue(hits.Any(static d => d.UiKey == "collapsed-panel"));
        Assert.IsTrue(hits.Any(static d => d.UiKey == "collapsed-image"));
    }

    /// <summary>Verifies rule 7 (<c>UI_RELATIVE_PLUS_FIXED</c>) warns on positive relative + fixed sizing along a list axis.</summary>
    [TestMethod]
    public void RelativePlusFixedTriggersWarningInsideLists()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root, out var hList)
            .SizeRelativeV((0, 0))
            .SizeV((400, 60))
            .OffsetV((20, 20))
            .InnerLayoutV(InnerLayout.HorizontalList);

        UiSyntax.Node(hList)
            .SizeRelativeV((0.5f, 1f))
            .SizeV((20, 0))
            .UiKeyV("bad-h-item");

        UiSyntax.Node(root, out var vList)
            .SizeRelativeV((0, 0))
            .SizeV((200, 300))
            .OffsetV((20, 100))
            .InnerLayoutV(InnerLayout.VerticalList);

        UiSyntax.Node(vList)
            .SizeRelativeV((1f, 0.5f))
            .SizeV((0, 20))
            .UiKeyV("bad-v-item");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.RelativePlusFixed).ToArray();
        Assert.AreEqual(2, hits.Length);
        Assert.IsTrue(hits.All(static d => d.Severity == BridgeUiAuditSeverity.Warning));
        Assert.IsTrue(hits.Any(static d => d.UiKey == "bad-h-item"));
        Assert.IsTrue(hits.Any(static d => d.UiKey == "bad-v-item"));
    }

    /// <summary>Verifies rule 8 (<c>UI_OFFSCREEN_FOCUSABLE</c>) warns only for focusables offscreen outside scroll containers.</summary>
    [TestMethod]
    public void OffscreenFocusableTriggersWarningOutsideScrollViews()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((120, 32))
            .OffsetV((1400, 100))
            .IsFocusableV(true)
            .UiKeyV("lost-button");

        UiSyntax.Node(root, out var scroll)
            .SizeRelativeV((0, 0))
            .SizeV((200, 100))
            .OffsetV((20, 20))
            .IsScrollableV(true)
            .OnScrollF(static _ => { });

        UiSyntax.Node(scroll)
            .SizeRelativeV((0, 0))
            .SizeV((120, 32))
            .OffsetV((0, 900))
            .IsFocusableV(true)
            .UiKeyV("scrolled-button");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var hits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.OffscreenFocusable).ToArray();
        Assert.AreEqual(1, hits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Warning, hits[0].Severity);
        Assert.AreEqual("lost-button", hits[0].UiKey);
    }

    /// <summary>Verifies <c>GET /api/scopes/{id}/ui/audit</c> walks ancestor scopes and emits the documented JSON schema.</summary>
    [TestMethod]
    public async Task AuditHttpEndpointWalksAncestorsAndSerializesExpectedJson()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-audit-http");
        using var rootHost = RootHost.Start();
        using var harness = new BridgeTestUiHarness();
        rootHost.Root.Add(harness.Runtime);

        var root = (EntMut)harness.Root;
        UiSyntax.Node(root)
            .SizeRelativeV((0, 0))
            .SizeV((60, 24))
            .OffsetV((10, 10))
            .FontV(harness.Font)
            .FontSizeV(16)
            .TextColorV(Vec4.One)
            .TextV("Clipped Text Overflows Horizontally")
            .UiKeyV("clipped-btn");
        harness.Prepare();

        var graph = rootHost.Root.Get<InjectorScopeGraph>();
        var childScope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "MenuScope");

        using var bridge = new BridgeHost(graph, new("AuditHttp", 0, 1, workspace.Root));
        bridge.AddUiAuditor(new BridgeEngineUiAuditor());
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var childId = graph.GetId(childScope).Value;
        using var response = await http.GetAsync($"/api/scopes/{childId}/ui/audit?story=MainMenu");
        var rawJson = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, rawJson);

        using var doc = JsonDocument.Parse(rawJson);
        var jsonRoot = doc.RootElement;
        Assert.AreEqual("1280x720@1.0", jsonRoot.GetProperty("viewport").GetString());
        Assert.AreEqual("MainMenu", jsonRoot.GetProperty("story").GetString());
        Assert.AreEqual(1, jsonRoot.GetProperty("errorCount").GetInt32());
        Assert.AreEqual(0, jsonRoot.GetProperty("warningCount").GetInt32());
        Assert.AreEqual(2, jsonRoot.GetProperty("nodeCount").GetInt32());

        var first = jsonRoot.GetProperty("diagnostics")[0];
        Assert.AreEqual("UI_TEXT_CLIPPED_X", first.GetProperty("code").GetString());
        Assert.AreEqual("error", first.GetProperty("severity").GetString());
        Assert.AreEqual("Default/clipped-btn", first.GetProperty("path").GetString());
        Assert.AreEqual("clipped-btn", first.GetProperty("uiKey").GetString());
        Assert.IsTrue(first.GetProperty("entId").GetInt64() > 0);
        Assert.IsTrue(first.GetProperty("measured").GetProperty("w").GetSingle() > 300f);
        Assert.AreEqual(60f, first.GetProperty("available").GetProperty("w").GetSingle(), 0.1f);
        Assert.AreEqual(4, first.GetProperty("rect").GetArrayLength());
        Assert.AreEqual(4, first.GetProperty("screenRect").GetArrayLength());

        var parsed = JsonSerializer.Deserialize<BridgeUiAuditReport>(rawJson, JsonOptions);
        Assert.IsNotNull(parsed);
        Assert.AreEqual(1, parsed.ErrorCount);

        using var missing = await http.GetAsync("/api/scopes/999999/ui/audit");
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    /// <summary>Verifies <c>UI_PARENT_OVERFLOW</c> warns on 1px child bleed and <c>UI_FLOATING_COLLISION</c> catches narrow overlap.</summary>
    [TestMethod]
    public void ParentOverflowWarnsOnSmallBleedAndFloatingCatchesNarrowOverlap()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root, out var row)
            .SizeRelativeV((0, 0))
            .SizeV((200, 20))
            .OffsetV((20, 20));

        UiSyntax.Node(row)
            .AlignmentV(Alignment.Vertical)
            .SizeRelativeV((0, 0))
            .SizeV((76, 22))
            .UiKeyV("bleeding-btn");

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((100, 40))
            .OffsetV((50, 200))
            .ColorV((0.2f, 0.2f, 0.3f, 1f))
            .UiKeyV("narrow-a");

        UiSyntax.Node(root)
            .IsFloatingV(true)
            .SizeRelativeV((0, 0))
            .SizeV((100, 40))
            .OffsetV((148.5f, 200))
            .ColorV((0.3f, 0.2f, 0.2f, 1f))
            .UiKeyV("narrow-b");

        harness.Prepare();
        var report = BridgeEngineUiAuditor.Audit(harness.Runtime);

        var parentHits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.ParentOverflow).ToArray();
        Assert.AreEqual(1, parentHits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Warning, parentHits[0].Severity);
        Assert.AreEqual("bleeding-btn", parentHits[0].UiKey);

        var floatingHits = report.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.FloatingCollision).ToArray();
        Assert.AreEqual(1, floatingHits.Length);
        Assert.AreEqual(BridgeUiAuditSeverity.Error, floatingHits[0].Severity);
        Assert.AreEqual("narrow-b", floatingHits[0].UiKey);
    }

    /// <summary>Verifies <c>UI_UNEXPECTED_SCROLL</c> triggers on node-level <c>NoScrollOverflowV</c> or story-level enforcement.</summary>
    [TestMethod]
    public void UnexpectedScrollTriggersOnNodeFlagAndStoryEnforcement()
    {
        using var harness = new BridgeTestUiHarness();
        var root = (EntMut)harness.Root;

        UiSyntax.Node(root, out var formScroll)
            .SizeRelativeV((0, 0))
            .SizeV((240, 120))
            .OffsetV((20, 20))
            .IsScrollableV(true)
            .NoScrollOverflowV(true)
            .OnScrollF(static _ => { });

        UiSyntax.Node(formScroll)
            .SizeRelativeV((0, 0))
            .SizeV((240, 220))
            .UiKeyV("form-content");

        UiSyntax.Node(root, out var normalScroll)
            .SizeRelativeV((0, 0))
            .SizeV((240, 120))
            .OffsetV((300, 20))
            .IsScrollableV(true)
            .OnScrollF(static _ => { });

        UiSyntax.Node(normalScroll)
            .SizeRelativeV((0, 0))
            .SizeV((240, 220))
            .UiKeyV("list-content");

        harness.Prepare();

        var defaultReport = BridgeEngineUiAuditor.AuditSurface(harness.Runtime, harness.Runtime.Default, "Form", false);
        var defaultHits = defaultReport.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.UnexpectedScroll).ToArray();
        Assert.AreEqual(1, defaultHits.Length);
        Assert.AreEqual("form-content", defaultHits[0].UiKey);
        Assert.AreEqual(BridgeUiAuditSeverity.Error, defaultHits[0].Severity);

        var strictReport = BridgeEngineUiAuditor.AuditSurface(harness.Runtime, harness.Runtime.Default, "Form", true);
        var strictHits = strictReport.Diagnostics.Where(static d => d.Code == BridgeUiAuditCode.UnexpectedScroll).ToArray();
        Assert.AreEqual(2, strictHits.Length);
        Assert.IsTrue(strictHits.Any(static d => d.UiKey == "form-content"));
        Assert.IsTrue(strictHits.Any(static d => d.UiKey == "list-content"));
    }

    private static string FormatDiagnostics(BridgeUiAuditReport report) =>
        string.Join("; ", report.Diagnostics.Select(static d => $"{d.Code}@{d.Path}"));
}
