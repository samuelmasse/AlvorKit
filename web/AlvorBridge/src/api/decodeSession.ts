import type {
  BridgeScopeGraph,
  BridgeScopeNode,
  BridgeScopeServices,
  BridgeServiceDependency,
  BridgeServiceInfo,
  BridgeSessionSummary,
} from "../types/session";
import type { BridgeLogEntry, BridgeLogPage, BridgeScopeEvent, BridgeScopeEventPage } from "../types/telemetry";
import { bool, isObj, mapArr, num, optNum, optStr, str, strArr } from "./decodeCore";

export function decodeSession(raw: unknown): BridgeSessionSummary | null {
  if (!isObj(raw)) return null;

  return {
    protocolVersion: num(raw.protocolVersion),
    sessionId: str(raw.sessionId),
    name: str(raw.name, "AlvorBridge"),
    processId: num(raw.processId),
    port: num(raw.port),
    url: str(raw.url),
    startedUtc: str(raw.startedUtc),
    hasClock: bool(raw.hasClock),
    hasActions: bool(raw.hasActions),
    hasPatch: bool(raw.hasPatch),
    hasUi: bool(raw.hasUi),
  };
}

function decodeScopeNode(raw: unknown): BridgeScopeNode | null {
  if (!isObj(raw)) return null;

  return {
    id: num(raw.id),
    parentId: optNum(raw.parentId),
    scopeType: str(raw.scopeType),
    attributeType: optStr(raw.attributeType),
    label: optStr(raw.label),
    lifecycle: str(raw.lifecycle),
    createdRevision: num(raw.createdRevision),
    changedRevision: num(raw.changedRevision),
    serviceCount: num(raw.serviceCount),
    entCount: num(raw.entCount),
  };
}

export function decodeScopeGraph(raw: unknown): BridgeScopeGraph | null {
  if (!isObj(raw)) return null;

  return {
    revision: num(raw.revision),
    rootId: num(raw.rootId),
    nodes: mapArr(raw.nodes, decodeScopeNode),
  };
}

function decodeServiceDependency(raw: unknown): BridgeServiceDependency | null {
  if (!isObj(raw)) return null;

  return {
    parameterName: str(raw.parameterName),
    parameterType: str(raw.parameterType),
    resolvedType: optStr(raw.resolvedType),
    ownerScopeId: optNum(raw.ownerScopeId),
  };
}

function decodeServiceInfo(raw: unknown): BridgeServiceInfo | null {
  if (!isObj(raw)) return null;

  return {
    implementationType: str(raw.implementationType),
    role: str(raw.role),
    summary: optStr(raw.summary),
    aliases: strArr(raw.aliases),
    dependencies: mapArr(raw.dependencies, decodeServiceDependency),
  };
}

export function decodeScopeServices(raw: unknown): BridgeScopeServices | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    scopeType: str(raw.scopeType),
    scopeLabel: optStr(raw.scopeLabel),
    lifecycle: str(raw.lifecycle),
    count: num(raw.count),
    services: mapArr(raw.services, decodeServiceInfo),
  };
}

export function decodeScopeEvent(raw: unknown): BridgeScopeEvent | null {
  if (!isObj(raw)) return null;

  return {
    sequence: num(raw.sequence),
    timestampUtc: str(raw.timestampUtc),
    revision: num(raw.revision),
    category: str(raw.category),
    kind: str(raw.kind),
    scopeId: num(raw.scopeId),
    parentId: optNum(raw.parentId),
    scopeType: str(raw.scopeType),
    label: optStr(raw.label),
    serviceType: optStr(raw.serviceType),
    durationMs: optNum(raw.durationMs),
  };
}

export function decodeScopeEventPage(raw: unknown): BridgeScopeEventPage | null {
  if (!isObj(raw)) return null;

  return {
    latestSequence: num(raw.latestSequence),
    oldestSequence: num(raw.oldestSequence),
    capacity: num(raw.capacity, 512),
    events: mapArr(raw.events, decodeScopeEvent),
  };
}

export function decodeLogEntry(raw: unknown): BridgeLogEntry | null {
  if (!isObj(raw)) return null;

  return {
    sequence: num(raw.sequence),
    timestampUtc: str(raw.timestampUtc),
    level: str(raw.level),
    levelRank: num(raw.levelRank, 4),
    file: optStr(raw.file),
    line: optNum(raw.line),
    message: str(raw.message),
  };
}

export function decodeLogPage(raw: unknown): BridgeLogPage | null {
  if (!isObj(raw)) return null;

  return {
    latestSequence: num(raw.latestSequence),
    oldestSequence: num(raw.oldestSequence),
    capacity: num(raw.capacity, 1000),
    entries: mapArr(raw.entries, decodeLogEntry),
  };
}
