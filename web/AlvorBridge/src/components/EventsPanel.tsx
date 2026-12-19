import { formatNum, formatTime, shortType } from "../lib/format";
import type { BridgeScopeEvent } from "../types/telemetry";

export interface EventsPanelProps {
  readonly events: readonly BridgeScopeEvent[];
  readonly onSelectEvent: (scopeId: number, serviceTarget: string) => void;
}

export function EventsPanel({ events, onSelectEvent }: EventsPanelProps) {
  if (events.length === 0) {
    return <div className="empty">No events matching filter.</div>;
  }

  return (
    <>
      {events.map((ev) => {
        const primaryType = ev.category === "Service" && ev.serviceType ? ev.serviceType : ev.scopeType;
        const svcTarget =
          ev.category === "Service" && ev.serviceType ? ev.serviceType : ev.category === "Patch" ? "__patch__" : "";

        return (
          <button key={ev.sequence} className="ev-row" onClick={() => onSelectEvent(ev.scopeId, svcTarget)}>
            <span className="row-flex trunc">
              <span className="muted">{formatTime(ev.timestampUtc)}</span>
              <span className={`badge ${ev.kind}`}>{ev.kind}</span>
              <strong>{shortType(primaryType)}</strong>
              {ev.scopeId > 0 ? <span className="muted">#{ev.scopeId}</span> : null}
              {ev.label ? <span className="muted trunc">{ev.label}</span> : null}
            </span>
            <span className="row-flex muted" style={{ gap: 8, flex: "0 0 auto" }}>
              {ev.durationMs !== null ? <span className="muted">{formatNum(ev.durationMs)}ms</span> : null}
              <span>r{ev.revision}</span>
            </span>
          </button>
        );
      })}
    </>
  );
}
