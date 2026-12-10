namespace AlvorKit;

/// <summary>Streams live scope graph snapshots, timeline events, and runtime logs over Server-Sent Events.</summary>
internal static class BridgeSseStream
{
    private const int CountRefreshIntervalMs = 1_000;
    private const int PingIntervalMs = 15_000;
    private const int InitialLogLimit = 200;

    /// <summary>Writes initial snapshots and pushes incremental scope, live Ent count, and log updates until canceled.</summary>
    internal static async Task StreamAsync(
        Stream stream,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        bool includeEnded,
        bool includeServices,
        bool includeLogs,
        CancellationToken cancellationToken)
    {
        await BridgeHttp.WriteSseHeadersAsync(stream, cancellationToken);

        var scopeLog = telemetry.ScopeLog;
        var logs = telemetry.Logs;
        var lastGraph = BridgeScopeGraph.From(graph, graph.Snapshot(includeEnded));
        var initialTimeline = scopeLog.SnapshotSince(0, includeServices);
        var seenScopeSeq = initialTimeline.LatestSequence;
        long seenLogSeq = 0;

        await BridgeHttp.WriteSseEventAsync(stream, "scopes", lastGraph, cancellationToken);
        await BridgeHttp.WriteSseEventAsync(stream, "timeline", initialTimeline, cancellationToken);

        if (includeLogs)
        {
            var initialLogs = logs.Query(0, null, null, InitialLogLimit);
            seenLogSeq = initialLogs.LatestSequence;
            await BridgeHttp.WriteSseEventAsync(stream, "logs", initialLogs, cancellationToken);
        }

        var lastWriteTicks = Stopwatch.GetTimestamp();

        while (!cancellationToken.IsCancellationRequested)
        {
            var woke = await WaitNextAsync(scopeLog, logs, seenScopeSeq, seenLogSeq, includeLogs, cancellationToken);
            var wrote = false;

            var scopePage = scopeLog.SnapshotSince(seenScopeSeq, includeServices);
            var scopeChanged = scopePage.LatestSequence > seenScopeSeq;

            if (scopeChanged)
            {
                seenScopeSeq = scopePage.LatestSequence;

                if (scopePage.Events.Length > 0)
                {
                    await BridgeHttp.WriteSseEventAsync(stream, "scopeEvent", scopePage.Events, cancellationToken);
                    wrote = true;
                }
            }

            if (scopeChanged || !woke)
            {
                var updatedGraph = BridgeScopeGraph.From(graph, graph.Snapshot(includeEnded));

                if (scopeChanged || !BridgeScopeGraph.StructurallyEqual(lastGraph, updatedGraph))
                {
                    lastGraph = updatedGraph;
                    await BridgeHttp.WriteSseEventAsync(stream, "scopes", updatedGraph, cancellationToken);
                    wrote = true;
                }
            }

            if (includeLogs)
            {
                var logPage = logs.Query(seenLogSeq, null, null, InitialLogLimit);

                if (logPage.LatestSequence > seenLogSeq)
                {
                    seenLogSeq = logPage.LatestSequence;

                    if (logPage.Entries.Length > 0)
                    {
                        await BridgeHttp.WriteSseEventAsync(stream, "logEntry", logPage.Entries, cancellationToken);
                        wrote = true;
                    }
                }
            }

            if (wrote)
            {
                lastWriteTicks = Stopwatch.GetTimestamp();
            }
            else if (Stopwatch.GetElapsedTime(lastWriteTicks).TotalMilliseconds >= PingIntervalMs)
            {
                await BridgeHttp.WriteSsePingAsync(stream, cancellationToken);
                lastWriteTicks = Stopwatch.GetTimestamp();
            }
        }
    }

    private static async Task<bool> WaitNextAsync(
        BridgeScopeLog scopeLog,
        BridgeLogBuffer logs,
        long seenScopeSeq,
        long seenLogSeq,
        bool includeLogs,
        CancellationToken cancellationToken)
    {
        var scopeTask = scopeLog.GetChangeTask(seenScopeSeq);
        var waitTask = includeLogs ? Task.WhenAny(scopeTask, logs.GetChangeTask(seenLogSeq)) : scopeTask;

        try
        {
            await waitTask.WaitAsync(TimeSpan.FromMilliseconds(CountRefreshIntervalMs), cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }
}
