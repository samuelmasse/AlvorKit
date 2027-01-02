using System.Text.Json;

namespace AlvorKit;

/// <summary>Bridges live <see cref="BridgeEngineUiView"/> and <see cref="BridgeEngineUiAuditor"/> into AlvorSense UI commands.</summary>
/// <param name="graph">Active dependency injection scope graph inspected for live UI runtimes.</param>
/// <param name="uiView">Engine UI hierarchy and layout capture provider.</param>
/// <param name="uiAuditor">Engine UI layout, typography, and glyph auditor.</param>
internal class BridgeAgentUiLocator(
    InjectorScopeGraph graph,
    BridgeEngineUiView uiView,
    BridgeEngineUiAuditor uiAuditor) : IAgentUiLocator
{
    private static readonly JsonSerializerOptions AuditJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <inheritdoc />
    public bool TryLocateByText(string query, bool exact, int index, out AgentUiTarget target)
    {
        if (TryCapture(out var capture) && BridgeUiLocator.TryFindByText(capture, query, exact, index, out var match))
        {
            target = ToAgentTarget(match);
            return true;
        }

        target = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryLocateByKey(string key, out AgentUiTarget target)
    {
        if (TryCapture(out var capture) && BridgeUiLocator.TryFindByKey(capture, key, out var match))
        {
            target = ToAgentTarget(match);
            return true;
        }

        target = default;
        return false;
    }

    /// <inheritdoc />
    public string FormatTree(bool visibleOnly) =>
        TryCapture(out var capture) ? BridgeUiLocator.FormatTree(capture, visibleOnly) : "No active UI runtime.";

    /// <inheritdoc />
    public AgentUiAuditSummary RunAudit()
    {
        var report = AuditActiveScope();
        var json = JsonSerializer.Serialize(report, AuditJsonOptions);
        var compact = FormatCompactAudit(report);
        return new(report.ErrorCount, report.WarningCount, report.NodeCount, compact, json);
    }

    private bool TryCapture(out BridgeUiCapture capture)
    {
        var scope = FindUiScope();

        if (scope != null && uiView.TryCaptureUi(scope, out capture))
            return true;

        capture = default;
        return false;
    }

    private BridgeUiAuditReport AuditActiveScope()
    {
        var scope = FindUiScope();

        if (scope != null && uiAuditor.TryAuditUi(scope, out var report))
            return report;

        return new("0x0@1.0", "", 0, 0, 0, []);
    }

    private InjectorScope? FindUiScope()
    {
        var snapshot = graph.Snapshot(true);

        for (var i = snapshot.Nodes.Length - 1; i >= 0; i--)
        {
            if (graph.TryGetActiveScope(snapshot.Nodes[i].Id, out var scope) && uiView.HasUi(scope))
                return scope;
        }

        return null;
    }

    private static AgentUiTarget ToAgentTarget(BridgeUiLocatedNode match) =>
        new(match.NodePath, match.Node.UiKey, match.ScreenCenter, match.Node.ScreenRect, match.Node.Kind);

    private static string FormatCompactAudit(BridgeUiAuditReport report)
    {
        var sb = new StringBuilder();
        sb.AppendFormat(
            CultureInfo.InvariantCulture,
            "Audit {0}: {1} error(s), {2} warning(s) ({3} nodes)",
            report.Viewport,
            report.ErrorCount,
            report.WarningCount,
            report.NodeCount);

        for (var i = 0; i < report.Diagnostics.Length; i++)
        {
            var diag = report.Diagnostics[i];
            sb.Append('\n')
                .Append("  [")
                .Append(diag.Severity)
                .Append("] ")
                .Append(diag.Code)
                .Append(' ')
                .Append(diag.Path);
        }

        return sb.ToString();
    }
}
