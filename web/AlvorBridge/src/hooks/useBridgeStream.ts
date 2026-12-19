import { useCallback, useEffect, useRef, useState } from "react";
import { fetchClock, fetchHeartbeat, fetchPatch, fetchSession } from "../api/endpoints";
import { connectBridgeStream } from "../api/stream";
import type { BridgePatchCapabilities } from "../types/patchDiff";
import type { BridgeScopeGraph, BridgeSessionSummary, ConnStatus } from "../types/session";
import type {
  BridgeClockState,
  BridgeHeartbeatSnapshot,
  BridgeLogPage,
  BridgeScopeEventPage,
} from "../types/telemetry";
import { useAutoPoll } from "./useAutoPoll";

const EMPTY_TIMELINE: BridgeScopeEventPage = { latestSequence: 0, oldestSequence: 0, capacity: 512, events: [] };
const EMPTY_LOGS: BridgeLogPage = { latestSequence: 0, oldestSequence: 0, capacity: 1000, entries: [] };

export interface BridgeStreamState {
  readonly connStatus: ConnStatus;
  readonly session: BridgeSessionSummary | null;
  readonly graph: BridgeScopeGraph | null;
  readonly timeline: BridgeScopeEventPage;
  readonly logBuffer: BridgeLogPage;
  readonly clockState: BridgeClockState | null;
  readonly patchData: BridgePatchCapabilities | null;
  readonly heartbeatData: BridgeHeartbeatSnapshot | null;
  readonly clearedSeq: number;
  readonly clearedLogSeq: number;
  readonly refreshClock: () => void;
  readonly refreshPatch: () => void;
  readonly refreshHeartbeat: () => void;
  readonly setClockState: (next: BridgeClockState | null) => void;
  readonly updateNodeEntCount: (scopeId: number, totalLive: number) => void;
  readonly clearEvents: () => void;
  readonly clearLogs: () => void;
}

export function useBridgeStream(showEnded: boolean): BridgeStreamState {
  const [connStatus, setConnStatus] = useState<ConnStatus>("");
  const [session, setSession] = useState<BridgeSessionSummary | null>(null);
  const [graph, setGraph] = useState<BridgeScopeGraph | null>(null);
  const [timeline, setTimeline] = useState<BridgeScopeEventPage>(EMPTY_TIMELINE);
  const [logBuffer, setLogBuffer] = useState<BridgeLogPage>(EMPTY_LOGS);
  const [clockState, setClockState] = useState<BridgeClockState | null>(null);
  const [patchData, setPatchData] = useState<BridgePatchCapabilities | null>(null);
  const [heartbeatData, setHeartbeatData] = useState<BridgeHeartbeatSnapshot | null>(null);
  const [clearedSeq, setClearedSeq] = useState(0);
  const [clearedLogSeq, setClearedLogSeq] = useState(0);

  const needsSessionRef = useRef(true);
  const sessionIdRef = useRef<string | null>(null);

  const refreshClock = useCallback(() => {
    void fetchClock().then((data) => {
      if (data) setClockState(data);
    });
  }, []);

  const refreshPatch = useCallback(() => {
    void fetchPatch().then((data) => {
      if (data) setPatchData(data);
    });
  }, []);

  const refreshHeartbeat = useCallback(() => {
    if (document.hidden) return;

    void fetchHeartbeat().then((data) => {
      if (data) setHeartbeatData(data);
    });
  }, []);

  const refreshSession = useCallback(() => {
    needsSessionRef.current = false;

    void fetchSession().then((next) => {
      if (!next) {
        needsSessionRef.current = true;

        return;
      }

      if (sessionIdRef.current !== null && sessionIdRef.current !== next.sessionId) {
        setClearedSeq(0);
        setClearedLogSeq(0);
      }

      sessionIdRef.current = next.sessionId;
      setSession(next);
      if (next.hasClock) refreshClock();
      refreshPatch();
      refreshHeartbeat();
    });
  }, [refreshClock, refreshHeartbeat, refreshPatch]);

  useEffect(() => {
    refreshSession();
  }, [refreshSession]);

  useEffect(() => {
    setConnStatus("");
    const source = connectBridgeStream(showEnded, {
      onScopes: (nextGraph) => {
        setConnStatus("live");
        if (needsSessionRef.current) refreshSession();
        setGraph(nextGraph);
      },
      onTimeline: (page) => {
        setConnStatus("live");
        setTimeline(page);
      },
      onScopeEvents: (incoming) => {
        setConnStatus("live");
        let sawPatch = false;

        for (const ev of incoming) {
          if (ev.category === "Patch") sawPatch = true;
        }

        setTimeline((prev) => {
          const events = [...prev.events];
          let latest = prev.latestSequence;

          for (const ev of incoming) {
            if (ev.sequence > latest) {
              events.push(ev);
              latest = ev.sequence;
            }
          }

          const cap = prev.capacity || 512;
          const sliced = events.length > cap ? events.slice(events.length - cap) : events;
          const oldest = sliced[0]?.sequence ?? 0;

          return { latestSequence: latest, oldestSequence: oldest, capacity: cap, events: sliced };
        });

        if (sawPatch) refreshPatch();
      },
      onLogs: (page) => {
        setLogBuffer(page);
      },
      onLogEntries: (incoming) => {
        setLogBuffer((prev) => {
          const entries = [...prev.entries];
          let latest = prev.latestSequence;

          for (const entry of incoming) {
            if (entry.sequence > latest) {
              entries.push(entry);
              latest = entry.sequence;
            }
          }

          const cap = prev.capacity || 1000;
          const sliced = entries.length > cap ? entries.slice(entries.length - cap) : entries;
          const oldest = sliced[0]?.sequence ?? 0;

          return { latestSequence: latest, oldestSequence: oldest, capacity: cap, entries: sliced };
        });
      },
      onError: () => {
        needsSessionRef.current = true;
        setConnStatus("down");
      },
    });

    return () => source.close();
  }, [showEnded, refreshPatch, refreshSession]);

  useAutoPoll(true, 2000, refreshHeartbeat, false);
  useAutoPoll(Boolean(session?.hasClock), 1000, refreshClock, false);

  const updateNodeEntCount = useCallback((scopeId: number, totalLive: number) => {
    setGraph((prev) => {
      if (!prev) return prev;

      const idx = prev.nodes.findIndex((n) => n.id === scopeId);
      const target = idx >= 0 ? prev.nodes[idx] : undefined;

      if (!target || target.entCount === totalLive) return prev;

      const nextNodes = prev.nodes.map((n) => (n.id === scopeId ? { ...n, entCount: totalLive } : n));

      return { ...prev, nodes: nextNodes };
    });
  }, []);

  const clearEvents = useCallback(() => {
    setClearedSeq(timeline.latestSequence);
  }, [timeline.latestSequence]);

  const clearLogs = useCallback(() => {
    setClearedLogSeq(logBuffer.latestSequence);
  }, [logBuffer.latestSequence]);

  return {
    connStatus,
    session,
    graph,
    timeline,
    logBuffer,
    clockState,
    patchData,
    heartbeatData,
    clearedSeq,
    clearedLogSeq,
    refreshClock,
    refreshPatch,
    refreshHeartbeat,
    setClockState,
    updateNodeEntCount,
    clearEvents,
    clearLogs,
  };
}
