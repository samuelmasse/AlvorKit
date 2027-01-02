namespace AlvorKit;

/// <summary>Frame-stepped state machine executing a multi-story, multi-viewport sweep without blocking rendering.</summary>
/// <param name="runId">Unique verify run identifier.</param>
/// <param name="items">Ordered story and viewport pairs to mount, play, capture, and audit.</param>
/// <param name="outDir">Optional output directory receiving per-tile PNGs and default artifacts.</param>
/// <param name="contactSheetPath">Optional explicit contact sheet PNG output path.</param>
/// <param name="auditJsonPath">Optional explicit combined audit JSON output path.</param>
/// <param name="completion">Task completion source fulfilled when all tiles finish.</param>
internal class WorkbenchVerifySession(
    string runId,
    (string StoryId, WorkbenchViewportSpec Viewport)[] items,
    string? outDir,
    string? contactSheetPath,
    string? auditJsonPath,
    TaskCompletionSource<WorkbenchVerifyResult> completion)
{
    private readonly long startedTicks = Stopwatch.GetTimestamp();
    private readonly List<WorkbenchTileCapture> tileCaptures = [];
    private readonly List<WorkbenchVerifyTileResult> tileResults = [];
    private int currentIndex;
    private long tileStartTicks;

    /// <summary>Gets whether all tiles have been processed.</summary>
    internal bool IsComplete => currentIndex >= items.Length;

    /// <summary>Gets the current story identifier and viewport pair to prepare.</summary>
    internal (string StoryId, WorkbenchViewportSpec Viewport) Current => items[currentIndex];

    /// <summary>Marks the start of the active tile's mount and capture timer.</summary>
    internal void BeginTile() => tileStartTicks = Stopwatch.GetTimestamp();

    /// <summary>Records one captured RGBA tile and its audit report, advancing to the next tile.</summary>
    internal void RecordTile(
        string storyId,
        WorkbenchViewportSpec viewport,
        int width,
        int height,
        byte[] rgba,
        byte[] pngBytes,
        BridgeUiAuditReport audit)
    {
        var durationMs = Stopwatch.GetElapsedTime(tileStartTicks).TotalMilliseconds;
        var hasDiagnostics = audit.ErrorCount > 0 || audit.WarningCount > 0;
        var sheetRgba = hasDiagnostics ? WorkbenchAuditAnnotator.Annotate(rgba, width, height, audit) : rgba;
        string? writtenPng = null;
        string? writtenAnnotatedPng = null;

        if (!string.IsNullOrWhiteSpace(outDir))
        {
            Directory.CreateDirectory(outDir);
            var safeBase = SanitizeFileName($"{storyId}__{viewport.Canonical}");
            writtenPng = Path.Join(outDir, safeBase + ".png");
            File.WriteAllBytes(writtenPng, pngBytes);

            if (hasDiagnostics)
            {
                writtenAnnotatedPng = Path.Join(outDir, safeBase + "__annotated.png");
                var annotatedBytes = BridgePngEncoder.EncodeRgba(sheetRgba, width, height, 0).Bytes;
                File.WriteAllBytes(writtenAnnotatedPng, annotatedBytes);
            }
        }

        tileCaptures.Add(new(storyId, viewport.Canonical, width, height, sheetRgba, audit.ErrorCount, audit.WarningCount, durationMs));
        tileResults.Add(new(
            storyId, viewport.Canonical, width, height,
            audit.ErrorCount, audit.WarningCount, audit.NodeCount,
            durationMs, writtenPng, writtenAnnotatedPng, audit));
        currentIndex++;
    }

    /// <summary>Composes the contact sheet, writes artifacts, caches in <paramref name="server"/>, and completes the sweep.</summary>
    internal WorkbenchVerifyResult Finish(WorkbenchServer server)
    {
        var totalErrors = 0;
        var totalWarnings = 0;

        for (var i = 0; i < tileResults.Count; i++)
        {
            totalErrors += tileResults[i].ErrorCount;
            totalWarnings += tileResults[i].WarningCount;
        }

        string? sheetUrl = null;
        string? resolvedSheetPath = contactSheetPath;

        if (string.IsNullOrWhiteSpace(resolvedSheetPath) && !string.IsNullOrWhiteSpace(outDir))
            resolvedSheetPath = Path.Join(outDir, "contact-sheet.png");

        if (tileCaptures.Count > 0)
        {
            var sheetPng = WorkbenchContactSheet.ComposePng(tileCaptures.ToArray());
            server.History.AddContactSheet(runId, sheetPng);
            sheetUrl = $"/api/verify/{runId}/contact-sheet.png";

            if (!string.IsNullOrWhiteSpace(resolvedSheetPath))
            {
                EnsureParentDir(resolvedSheetPath);
                File.WriteAllBytes(resolvedSheetPath, sheetPng);
            }
        }
        else resolvedSheetPath = null;

        var resolvedAuditPath = auditJsonPath;

        if (string.IsNullOrWhiteSpace(resolvedAuditPath) && !string.IsNullOrWhiteSpace(outDir))
            resolvedAuditPath = Path.Join(outDir, "audit.json");

        var totalMs = Stopwatch.GetElapsedTime(startedTicks).TotalMilliseconds;
        var result = new WorkbenchVerifyResult(
            totalErrors == 0,
            runId,
            tileResults.Count,
            totalErrors,
            totalWarnings,
            totalMs,
            sheetUrl,
            resolvedSheetPath,
            resolvedAuditPath,
            [.. tileResults],
            null,
            DateTimeOffset.UtcNow);

        if (!string.IsNullOrWhiteSpace(resolvedAuditPath))
        {
            EnsureParentDir(resolvedAuditPath);
            File.WriteAllText(resolvedAuditPath, JsonSerializer.Serialize(result, WorkbenchJson.Indented), Encoding.UTF8);
        }

        server.Events.Publish("verify", result);
        completion.TrySetResult(result);
        return result;
    }

    /// <summary>Fails the sweep with <paramref name="error"/>.</summary>
    internal void Fail(string error)
    {
        var totalMs = Stopwatch.GetElapsedTime(startedTicks).TotalMilliseconds;
        completion.TrySetResult(new(
            false, runId, tileResults.Count, 1, 0, totalMs,
            null, null, null, [.. tileResults], error, DateTimeOffset.UtcNow));
    }

    private static void EnsureParentDir(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));

        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    private static string SanitizeFileName(string raw)
    {
        var sb = new StringBuilder(raw.Length);

        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];
            sb.Append(char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_');
        }

        return sb.ToString();
    }
}
