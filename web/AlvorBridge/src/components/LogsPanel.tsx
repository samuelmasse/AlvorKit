import { formatTime } from "../lib/format";
import type { BridgeLogEntry } from "../types/telemetry";

export interface LogsPanelProps {
  readonly entries: readonly BridgeLogEntry[];
}

export function LogsPanel({ entries }: LogsPanelProps) {
  if (entries.length === 0) {
    return <div className="empty">No log entries matching filter.</div>;
  }

  return (
    <>
      {entries.slice(0, 400).map((l) => (
        <div key={l.sequence} className="log-row" title={l.message}>
          <span className="muted">{formatTime(l.timestampUtc)}</span>
          <span className={`badge lvl-${l.level}`} style={{ minWidth: 48 }}>
            {l.level}
          </span>
          {l.file ? (
            <span className="muted">
              {l.file}
              {l.line ? `:${l.line}` : ""}
            </span>
          ) : null}
          <span className="log-msg">{l.message}</span>
        </div>
      ))}
    </>
  );
}
