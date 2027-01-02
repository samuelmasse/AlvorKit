namespace AlvorKit;

/// <summary>Aggregates per-host live ring buffers, Ent ID table, and baseline diff storage for <see cref="BridgeHost"/>.</summary>
internal class BridgeTelemetry
{
    private readonly BridgeScopeLog scopeLog = new();
    private readonly BridgeEntTable entTable = new();
    private readonly BridgeLogBuffer logs = new();
    private readonly BridgePerfTracker perf = new();
    private readonly BridgeDiffStore diffs = new();
    private readonly BridgeCodeState code = new();
    private readonly BridgeLiveEventBuffer liveEvents = new();

    /// <summary>Gets the scope lifecycle and service resolution timeline log.</summary>
    internal BridgeScopeLog ScopeLog => scopeLog;

    /// <summary>Gets the per-scope opaque Ent identifier map.</summary>
    internal BridgeEntTable EntTable => entTable;

    /// <summary>Gets the live runtime log ring buffer.</summary>
    internal BridgeLogBuffer Logs => logs;

    /// <summary>Gets the rolling frame-timing and GC sample tracker.</summary>
    internal BridgePerfTracker Perf => perf;

    /// <summary>Gets the bounded baseline snapshot and state diff store.</summary>
    internal BridgeDiffStore Diffs => diffs;

    /// <summary>Gets live code eval references, heartbeat lane, and hot-patch ledger state.</summary>
    internal BridgeCodeState Code => code;

    /// <summary>Gets the live SSE telemetry buffer for frame, audit, and interaction events.</summary>
    internal BridgeLiveEventBuffer LiveEvents => liveEvents;
}
