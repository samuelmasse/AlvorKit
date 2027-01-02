namespace AlvorKit;

/// <summary>Deterministic fake UI locator used to test UI-aware AlvorSense commands.</summary>
internal class FakeAgentUiLocator(
    AgentUiTarget[] targets,
    string fullTree,
    string visibleTree,
    AgentUiAuditSummary auditSummary) : IAgentUiLocator
{
    private bool? lastTreeVisibleOnly;
    private string? lastTextQuery;
    private bool lastTextExact;
    private int lastTextIndex;
    private string? lastKeyQuery;
    private int auditCalls;

    internal bool? LastTreeVisibleOnly => lastTreeVisibleOnly;
    internal string? LastTextQuery => lastTextQuery;
    internal bool LastTextExact => lastTextExact;
    internal int LastTextIndex => lastTextIndex;
    internal string? LastKeyQuery => lastKeyQuery;
    internal int AuditCalls => auditCalls;

    /// <inheritdoc />
    public bool TryLocateByText(string query, bool exact, int index, out AgentUiTarget target)
    {
        lastTextQuery = query;
        lastTextExact = exact;
        lastTextIndex = index;
        var matched = 0;

        foreach (var candidate in targets)
        {
            var isMatch = exact
                ? candidate.Label.Equals(query, StringComparison.OrdinalIgnoreCase)
                : candidate.Label.Contains(query, StringComparison.OrdinalIgnoreCase);

            if (!isMatch)
                continue;

            if (matched == index)
            {
                target = candidate;
                return true;
            }

            matched++;
        }

        target = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryLocateByKey(string key, out AgentUiTarget target)
    {
        lastKeyQuery = key;

        foreach (var candidate in targets)
        {
            if (candidate.UiKey != null && candidate.UiKey.Equals(key, StringComparison.Ordinal))
            {
                target = candidate;
                return true;
            }
        }

        target = default;
        return false;
    }

    /// <inheritdoc />
    public string FormatTree(bool visibleOnly)
    {
        lastTreeVisibleOnly = visibleOnly;
        return visibleOnly ? visibleTree : fullTree;
    }

    /// <inheritdoc />
    public AgentUiAuditSummary RunAudit()
    {
        auditCalls++;
        return auditSummary;
    }
}
