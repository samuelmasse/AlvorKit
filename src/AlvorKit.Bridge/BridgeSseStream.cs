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
        var liveEvents = telemetry.LiveEvents;
        var lastGraph = BridgeScopeGraph.From(graph, graph.Snapshot(includeEnded));
        var initialTimeline = scopeLog.SnapshotSince(0, includeServices);
        var seenScopeSeq = initialTimeline.LatestSequence;
        var seenLiveSeq = liveEvents.LatestSequence;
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
            var woke = await WaitNextAsync(
                scopeLog, logs, liveEvents, seenScopeSeq, seenLogSeq, seenLiveSeq, includeLogs, cancellationToken);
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

            var (latestLiveSeq, liveBatch) = liveEvents.SnapshotSince(seenLiveSeq);

            if (latestLiveSeq > seenLiveSeq)
            {
                seenLiveSeq = latestLiveSeq;

                for (var i = 0; i < liveBatch.Length; i++)
                {
                    await BridgeHttp.WriteSseRawEventAsync(
                        stream, liveBatch[i].EventName, liveBatch[i].JsonPayload, cancellationToken);
                    wrote = true;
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
        BridgeLiveEventBuffer liveEvents,
        long seenScopeSeq,
        long seenLogSeq,
        long seenLiveSeq,
        bool includeLogs,
        CancellationToken cancellationToken)
    {
        var scopeTask = scopeLog.GetChangeTask(seenScopeSeq);
        var liveTask = liveEvents.GetChangeTask(seenLiveSeq);
        var waitTask = includeLogs
            ? Task.WhenAny(scopeTask, liveTask, logs.GetChangeTask(seenLogSeq))
            : Task.WhenAny(scopeTask, liveTask);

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
