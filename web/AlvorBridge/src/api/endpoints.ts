import type { BridgeEntDetail, BridgeScopeEnts } from "../types/ents";
import type { BridgeDiffResult, BridgeDiffSnapshotInfo, BridgePatchCapabilities } from "../types/patchDiff";
import type { BridgeScopeServices, BridgeSessionSummary } from "../types/session";
import type { BridgeSpatialSnapshot } from "../types/spatial";
import type {
  BridgeActionInfo,
  BridgeActionResult,
  BridgeClockCommand,
  BridgeClockState,
  BridgeGpuSnapshot,
  BridgeHeartbeatSnapshot,
  BridgePerfSnapshot,
  BridgeSectionData,
} from "../types/telemetry";
import type { BridgeUiSnapshot } from "../types/ui";
import { decodeEntDetail, decodeScopeEnts } from "./decodeEnts";
import { decodeSpatialSnapshot, decodeUiSnapshot } from "./decodeVisuals";
import { decodeDiffResult, decodeDiffSnapshotInfo, decodePatchCapabilities } from "./decodePatchDiff";
import { decodeScopeServices, decodeSession } from "./decodeSession";
import {
  decodeActionResult,
  decodeActionsList,
  decodeClockState,
  decodeGpuSnapshot,
  decodeHeartbeat,
  decodePerfSnapshot,
  decodeSectionData,
} from "./decodeTelemetry";
import {
  bridgeMutate,
  buildEntsUrl,
  fetchDecoded,
  fetchDecodedStrict,
  parseJsonSafe,
  type EntsQueryParams,
  type MutationResult,
} from "./http";

export function fetchSession(): Promise<BridgeSessionSummary | null> {
  return fetchDecoded("/api/session", decodeSession);
}

export function fetchScopeServices(scopeId: number): Promise<BridgeScopeServices | null> {
  return fetchDecoded(`/api/scopes/${scopeId}/services`, decodeScopeServices);
}

export function fetchScopeEnts(scopeId: number, query: EntsQueryParams): Promise<BridgeScopeEnts> {
  return fetchDecodedStrict(buildEntsUrl(scopeId, query), decodeScopeEnts);
}

export interface EntDetailFetchResult {
  readonly notFound: boolean;
  readonly detail: BridgeEntDetail | null;
}

export async function fetchEntDetail(scopeId: number, entId: string): Promise<EntDetailFetchResult> {
  const res = await fetch(`/api/scopes/${scopeId}/ents/${encodeURIComponent(entId)}`);

  if (!res.ok) return { notFound: true, detail: null };

  const raw = parseJsonSafe(await res.text());

  return { notFound: false, detail: decodeEntDetail(raw) };
}

export function buildSpatialUrl(scopeId: number, showProps: boolean): string {
  return showProps ? `/api/scopes/${scopeId}/spatial` : `/api/scopes/${scopeId}/spatial?exclude=prop`;
}

export function fetchSpatial(scopeId: number, showProps: boolean): Promise<BridgeSpatialSnapshot | null> {
  return fetchDecoded(buildSpatialUrl(scopeId, showProps), decodeSpatialSnapshot);
}

export function fetchUi(scopeId: number): Promise<BridgeUiSnapshot | null> {
  return fetchDecoded(`/api/scopes/${scopeId}/ui`, decodeUiSnapshot);
}

export function fetchGpu(scopeId: number): Promise<BridgeGpuSnapshot | null> {
  return fetchDecoded(`/api/scopes/${scopeId}/gpu`, decodeGpuSnapshot);
}

export function fetchSection(scopeId: number, name: string): Promise<BridgeSectionData | null> {
  return fetchDecoded(`/api/scopes/${scopeId}/sections/${encodeURIComponent(name)}`, decodeSectionData);
}

export function fetchActions(): Promise<BridgeActionInfo[] | null> {
  return fetchDecoded("/api/actions", decodeActionsList);
}

export function fetchPerf(): Promise<BridgePerfSnapshot | null> {
  return fetchDecoded("/api/perf", decodePerfSnapshot);
}

export function fetchPatch(): Promise<BridgePatchCapabilities | null> {
  return fetchDecoded("/api/patch", decodePatchCapabilities);
}

export function fetchHeartbeat(): Promise<BridgeHeartbeatSnapshot | null> {
  return fetchDecoded("/api/heartbeat", decodeHeartbeat);
}

export function fetchClock(): Promise<BridgeClockState | null> {
  return fetchDecoded("/api/clock", decodeClockState);
}

export function applyClock(command: BridgeClockCommand): Promise<MutationResult<BridgeClockState>> {
  return bridgeMutate("/api/clock", "POST", command, decodeClockState);
}

export function mutateComponent(
  scopeId: number,
  entId: string,
  compName: string,
  payload: Readonly<{ value?: unknown; unset?: boolean }>,
): Promise<MutationResult<BridgeEntDetail>> {
  const url = `/api/scopes/${scopeId}/ents/${encodeURIComponent(entId)}/components/${encodeURIComponent(compName)}`;

  return bridgeMutate(url, "POST", payload, decodeEntDetail);
}

export function deleteEnt(scopeId: number, entId: string): Promise<MutationResult<null>> {
  const url = `/api/scopes/${scopeId}/ents/${encodeURIComponent(entId)}`;

  return bridgeMutate(url, "DELETE", undefined, () => null);
}

export function captureSnapshot(
  scopeId: number,
  entId: string | null,
): Promise<MutationResult<BridgeDiffSnapshotInfo>> {
  const body = entId ? { entId } : {};

  return bridgeMutate(`/api/scopes/${scopeId}/snapshots`, "POST", body, decodeDiffSnapshotInfo);
}

export function runDiff(scopeId: number, snapshotId: string | null): Promise<MutationResult<BridgeDiffResult>> {
  const body = snapshotId ? { snapshotId } : {};

  return bridgeMutate(`/api/scopes/${scopeId}/diff`, "POST", body, decodeDiffResult);
}

export function invokeAction(
  name: string,
  args: Readonly<Record<string, unknown>>,
): Promise<MutationResult<BridgeActionResult>> {
  return bridgeMutate(`/api/actions/${encodeURIComponent(name)}`, "POST", { args }, decodeActionResult);
}

export function frameImageUrl(scopeId: number, maxWidth: number): string {
  return `/api/scopes/${scopeId}/frame.bmp?maxWidth=${maxWidth}&t=${Date.now()}`;
}
