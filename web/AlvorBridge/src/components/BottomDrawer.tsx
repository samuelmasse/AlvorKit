import { useState } from "react";
import { shortType } from "../lib/format";
import type { BridgeLogPage, BridgeScopeEventPage } from "../types/telemetry";
import { EventsPanel } from "./EventsPanel";
import { LogsPanel } from "./LogsPanel";

export type EventFilter = "Scopes" | "All" | "Code" | "Services" | "Created" | "Ended";
export type LogLevelFilter = "All" | "Warn" | "Error";

const EVENT_FILTERS: readonly EventFilter[] = ["Scopes", "All", "Code", "Services", "Created", "Ended"];
const LOG_LEVELS: readonly (readonly [LogLevelFilter, string])[] = [
  ["All", "All"],
  ["Warn", "Warn+"],
  ["Error", "Error"],
];

export interface BottomDrawerProps {
  readonly timeline: BridgeScopeEventPage;
  readonly logBuffer: BridgeLogPage;
  readonly clearedSeq: number;
  readonly clearedLogSeq: number;
  readonly eventFilter: EventFilter;
  readonly onEventFilterChange: (filter: EventFilter) => void;
  readonly onClearEvents: () => void;
  readonly onClearLogs: () => void;
  readonly onSelectEvent: (scopeId: number, serviceTarget: string) => void;
}

export function BottomDrawer({
  timeline,
  logBuffer,
  clearedSeq,
  clearedLogSeq,
  eventFilter,
  onEventFilterChange,
  onClearEvents,
  onClearLogs,
  onSelectEvent,
}: BottomDrawerProps) {
  const [dockOpen, setDockOpen] = useState(false);
  const [dockTab, setDockTab] = useState<"events" | "logs">("events");
  const [logLevelFilter, setLogLevelFilter] = useState<LogLevelFilter>("All");
  const [logSearch, setLogSearch] = useState("");

  const visibleEvents = timeline.events
    .filter((e) => {
      if (e.sequence <= clearedSeq) return false;
      if (eventFilter === "All") return true;
      if (eventFilter === "Scopes") return e.category === "Scope";
      if (eventFilter === "Code") return e.category === "Eval" || e.category === "Patch";
      if (eventFilter === "Services") return e.category === "Service";

      return e.kind === eventFilter;
    })
    .slice()
    .reverse();

  const maxLogRank = logLevelFilter === "Error" ? 2 : logLevelFilter === "Warn" ? 3 : 99;
  const lq = logSearch.trim().toLowerCase();
  const visibleLogs = logBuffer.entries
    .filter((l) => {
      if (l.sequence <= clearedLogSeq) return false;
      if (l.levelRank > maxLogRank) return false;
      if (!lq) return true;

      return l.message.toLowerCase().includes(lq) || (l.file?.toLowerCase().includes(lq) ?? false);
    })
    .slice()
    .reverse();

  const latestLog = visibleLogs[0];
  const latestEv = visibleEvents[0];
  const latestEvLabel = latestEv?.label ? ` ${latestEv.label}` : "";
  const latestEvType = latestEv ? shortType(latestEv.serviceType || latestEv.scopeType) : "";
  const preview =
    dockTab === "logs"
      ? latestLog
        ? `· [${latestLog.level}] ${latestLog.message}`
        : ""
      : latestEv
        ? `· ${latestEv.kind} ${latestEvType} #${latestEv.scopeId}${latestEvLabel}`
        : "";

  return (
    <footer className="dock">
      <div className="dock-bar" onClick={() => setDockOpen((o) => !o)}>
        <div className="row-flex mono small trunc">
          <span>{dockOpen ? "▾" : "▸"}</span>
          <div className="seg" onClick={(e) => e.stopPropagation()}>
            <button
              className={dockTab === "events" ? "active" : undefined}
              onClick={() => {
                setDockTab("events");
                setDockOpen(true);
              }}
            >
              Events <span className="muted">{visibleEvents.length}</span>
            </button>
            <button
              className={dockTab === "logs" ? "active" : undefined}
              onClick={() => {
                setDockTab("logs");
                setDockOpen(true);
              }}
            >
              Logs <span className="muted">{visibleLogs.length}</span>
            </button>
          </div>
          <span className="muted trunc">{preview}</span>
        </div>

        {dockOpen && dockTab === "events" ? (
          <div className="pills" onClick={(e) => e.stopPropagation()}>
            {EVENT_FILTERS.map((f) => (
              <button
                key={f}
                className={`pill${eventFilter === f ? " active" : ""}`}
                onClick={() => onEventFilterChange(f)}
              >
                {f}
              </button>
            ))}
            <button className="pill" onClick={onClearEvents}>
              Clear
            </button>
          </div>
        ) : null}

        {dockOpen && dockTab === "logs" ? (
          <div className="pills" onClick={(e) => e.stopPropagation()}>
            {LOG_LEVELS.map(([lvl, label]) => (
              <button
                key={lvl}
                className={`pill${logLevelFilter === lvl ? " active" : ""}`}
                onClick={() => setLogLevelFilter(lvl)}
              >
                {label}
              </button>
            ))}
            <input
              type="text"
              className="mono"
              style={{ width: 160, padding: "1px 6px" }}
              placeholder="Filter logs..."
              value={logSearch}
              onChange={(e) => setLogSearch(e.target.value)}
            />
            <button className="pill" onClick={onClearLogs}>
              Clear
            </button>
          </div>
        ) : null}
      </div>

      {dockOpen ? (
        <div className="dock-body mono">
          {dockTab === "logs" ? (
            <LogsPanel entries={visibleLogs} />
          ) : (
            <EventsPanel events={visibleEvents} onSelectEvent={onSelectEvent} />
          )}
        </div>
      ) : null}
    </footer>
  );
}
