import type { BridgeScopeGraph } from "../types/session";
import type { BridgeLogEntry, BridgeLogPage, BridgeScopeEvent, BridgeScopeEventPage } from "../types/telemetry";
import { mapArr } from "./decodeCore";
import {
  decodeLogEntry,
  decodeLogPage,
  decodeScopeEvent,
  decodeScopeEventPage,
  decodeScopeGraph,
} from "./decodeSession";
import { parseJsonSafe } from "./http";

export interface BridgeStreamHandlers {
  readonly onScopes: (graph: BridgeScopeGraph) => void;
  readonly onTimeline: (page: BridgeScopeEventPage) => void;
  readonly onScopeEvents: (events: readonly BridgeScopeEvent[]) => void;
  readonly onLogs: (page: BridgeLogPage) => void;
  readonly onLogEntries: (entries: readonly BridgeLogEntry[]) => void;
  readonly onError: () => void;
}

function readEventPayload(event: Event): unknown {
  if (!(event instanceof MessageEvent) || typeof event.data !== "string") return null;

  return parseJsonSafe(event.data);
}

export function connectBridgeStream(showEnded: boolean, handlers: BridgeStreamHandlers): EventSource {
  const qs: string[] = [];

  if (showEnded) qs.push("ended=true");
  qs.push("services=true");
  qs.push("logs=true");

  const source = new EventSource(`/api/events?${qs.join("&")}`);

  source.addEventListener("scopes", (event) => {
    const graph = decodeScopeGraph(readEventPayload(event));

    if (graph) handlers.onScopes(graph);
  });

  source.addEventListener("timeline", (event) => {
    const page = decodeScopeEventPage(readEventPayload(event));

    if (page) handlers.onTimeline(page);
  });

  source.addEventListener("scopeEvent", (event) => {
    const events = mapArr(readEventPayload(event), decodeScopeEvent);

    if (events.length > 0) handlers.onScopeEvents(events);
  });

  source.addEventListener("logs", (event) => {
    const page = decodeLogPage(readEventPayload(event));

    if (page) handlers.onLogs(page);
  });

  source.addEventListener("logEntry", (event) => {
    const entries = mapArr(readEventPayload(event), decodeLogEntry);

    if (entries.length > 0) handlers.onLogEntries(entries);
  });

  source.onerror = () => {
    handlers.onError();
  };

  return source;
}
