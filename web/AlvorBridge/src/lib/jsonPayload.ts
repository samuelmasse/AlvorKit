import { buildEntsUrl, type EntsQueryParams } from "../api/http";
import type { EventFilter } from "../components/BottomDrawer";
import type { BridgeEntDetail, BridgeScopeEnts } from "../types/ents";
import type { BridgePatchCapabilities } from "../types/patchDiff";
import type { BridgeScopeGraph, BridgeScopeServices, JsonKind } from "../types/session";
import type { BridgeSpatialSnapshot } from "../types/spatial";
import type {
  BridgeActionInfo,
  BridgeClockState,
  BridgeGpuSnapshot,
  BridgeHeartbeatSnapshot,
  BridgeLogPage,
  BridgePerfSnapshot,
  BridgeScopeEventPage,
  BridgeSectionData,
} from "../types/telemetry";
import type { BridgeUiSnapshot } from "../types/ui";

export interface JsonPayloadInput {
  readonly jsonKind: JsonKind;
  readonly selectedId: number | null;
  readonly activeEntScopeId: number | null;
  readonly selectedEntId: string | null;
  readonly entDetail: BridgeEntDetail | null;
  readonly scopeEnts: BridgeScopeEnts | null;
  readonly entQuery: EntsQueryParams;
  readonly spatialData: BridgeSpatialSnapshot | null;
  readonly uiData: BridgeUiSnapshot | null;
  readonly gpuData: BridgeGpuSnapshot | null;
  readonly sectionData: BridgeSectionData | null;
  readonly activeSectionName: string;
  readonly perfData: BridgePerfSnapshot | null;
  readonly patchData: BridgePatchCapabilities | null;
  readonly heartbeatData: BridgeHeartbeatSnapshot | null;
  readonly actionsList: readonly BridgeActionInfo[] | null;
  readonly clockState: BridgeClockState | null;
  readonly logBuffer: BridgeLogPage;
  readonly scopeServices: BridgeScopeServices | null;
  readonly graph: BridgeScopeGraph | null;
  readonly showEnded: boolean;
  readonly timeline: BridgeScopeEventPage;
  readonly eventFilter: EventFilter;
}

export function buildJsonViewPayload(input: JsonPayloadInput): {
  readonly endpoint: string;
  readonly jsonText: string;
} {
  const fmt = (data: unknown) => (data ? JSON.stringify(data, null, 2) : "{}");

  switch (input.jsonKind) {
    case "entDetail":
      return {
        endpoint:
          input.activeEntScopeId !== null && input.selectedEntId
            ? `GET /api/scopes/${input.activeEntScopeId}/ents/${input.selectedEntId}`
            : "GET /api/scopes/:id/ents/:entId",
        jsonText: fmt(input.entDetail),
      };
    case "ents":
      return {
        endpoint:
          input.selectedId !== null
            ? `GET ${buildEntsUrl(input.selectedId, input.entQuery)}`
            : "GET /api/scopes/:id/ents",
        jsonText: fmt(input.scopeEnts),
      };
    case "spatial":
      return {
        endpoint:
          input.selectedId !== null ? `GET /api/scopes/${input.selectedId}/spatial` : "GET /api/scopes/:id/spatial",
        jsonText: fmt(input.spatialData),
      };
    case "ui":
      return {
        endpoint: input.selectedId !== null ? `GET /api/scopes/${input.selectedId}/ui` : "GET /api/scopes/:id/ui",
        jsonText: fmt(input.uiData),
      };
    case "gpu":
      return {
        endpoint: input.selectedId !== null ? `GET /api/scopes/${input.selectedId}/gpu` : "GET /api/scopes/:id/gpu",
        jsonText: fmt(input.gpuData),
      };
    case "section":
      return {
        endpoint:
          input.selectedId !== null && input.activeSectionName
            ? `GET /api/scopes/${input.selectedId}/sections/${input.activeSectionName}`
            : "GET /api/scopes/:id/sections/:name",
        jsonText: fmt(input.sectionData),
      };
    case "perf":
      return { endpoint: "GET /api/perf", jsonText: fmt(input.perfData) };
    case "patch":
      return { endpoint: "GET /api/patch", jsonText: fmt(input.patchData) };
    case "heartbeat":
      return { endpoint: "GET /api/heartbeat", jsonText: fmt(input.heartbeatData) };
    case "actions":
      return {
        endpoint: "GET /api/actions",
        jsonText: input.actionsList ? JSON.stringify({ actions: input.actionsList }, null, 2) : "{}",
      };
    case "clock":
      return { endpoint: "GET /api/clock", jsonText: fmt(input.clockState) };
    case "logs":
      return { endpoint: "GET /api/logs", jsonText: JSON.stringify(input.logBuffer, null, 2) };
    case "services":
      return {
        endpoint:
          input.selectedId !== null ? `GET /api/scopes/${input.selectedId}/services` : "GET /api/scopes/:id/services",
        jsonText: fmt(input.scopeServices),
      };
    case "scopes":
      return {
        endpoint: input.showEnded ? "GET /api/scopes?ended=true" : "GET /api/scopes",
        jsonText: fmt(input.graph),
      };
    case "timeline": {
      const inc = input.eventFilter === "All" || input.eventFilter === "Services";
      const shown = inc ? input.timeline.events : input.timeline.events.filter((e) => e.category === "Scope");

      return {
        endpoint: inc ? "GET /api/timeline?services=true" : "GET /api/timeline",
        jsonText: JSON.stringify({ ...input.timeline, events: shown }, null, 2),
      };
    }
  }
}
