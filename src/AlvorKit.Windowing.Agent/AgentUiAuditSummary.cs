namespace AlvorKit;

/// <summary>Summarizes a UI layout and accessibility audit run through an agent UI locator.</summary>
/// <param name="ErrorCount">Total number of audit errors detected.</param>
/// <param name="WarningCount">Total number of audit warnings detected.</param>
/// <param name="NodeCount">Total number of inspected UI nodes.</param>
/// <param name="CompactReport">Human-readable compact summary suitable for command output.</param>
/// <param name="Json">Structured JSON representation of the full audit report.</param>
public readonly record struct AgentUiAuditSummary(
    int ErrorCount,
    int WarningCount,
    int NodeCount,
    string CompactReport,
    string Json);
