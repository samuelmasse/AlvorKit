import type {
  BridgeArenaInfo,
  BridgeBagInfo,
  BridgeComponentCount,
  BridgeEntComponentInfo,
  BridgeEntDetail,
  BridgeEntSummary,
  BridgeScopeEnts,
  BridgeSectionInfo,
} from "../types/ents";
import { bool, isObj, mapArr, num, numArr, optNum, optStr, optStrArr, str, strArr } from "./decodeCore";

function decodeArena(raw: unknown): BridgeArenaInfo | null {
  if (!isObj(raw)) return null;

  return { name: str(raw.name), type: str(raw.type), isAlive: bool(raw.isAlive), allocated: num(raw.allocated) };
}

function decodeBag(raw: unknown): BridgeBagInfo | null {
  if (!isObj(raw)) return null;

  return { type: str(raw.type), count: num(raw.count) };
}

function decodeCompCount(raw: unknown): BridgeComponentCount | null {
  if (!isObj(raw)) return null;

  return { name: str(raw.name), storage: str(raw.storage), count: num(raw.count) };
}

function decodeSectionInfo(raw: unknown): BridgeSectionInfo | null {
  if (!isObj(raw)) return null;

  return { name: str(raw.name), title: str(raw.title), kind: str(raw.kind) };
}

function decodeEntSummary(raw: unknown): BridgeEntSummary | null {
  if (!isObj(raw)) return null;

  return {
    id: str(raw.id),
    label: optStr(raw.label),
    kind: optStr(raw.kind),
    subtitle: optStr(raw.subtitle),
    category: optStr(raw.category),
    relevance: num(raw.relevance),
    isPlayer: bool(raw.isPlayer),
    distance: optNum(raw.distance),
    arenaName: optStr(raw.arenaName),
    arenaType: optStr(raw.arenaType),
    summary: str(raw.summary),
    componentCount: num(raw.componentCount),
    components: strArr(raw.components),
    bags: strArr(raw.bags),
  };
}

export function decodeScopeEnts(raw: unknown): BridgeScopeEnts | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    scopeType: str(raw.scopeType),
    scopeLabel: optStr(raw.scopeLabel),
    lifecycle: str(raw.lifecycle),
    playerEntId: optStr(raw.playerEntId),
    hasSpatial: bool(raw.hasSpatial),
    hasUi: bool(raw.hasUi),
    hasFrameCapture: bool(raw.hasFrameCapture),
    hasGpu: bool(raw.hasGpu),
    sections: mapArr(raw.sections, decodeSectionInfo),
    categories: strArr(raw.categories),
    arenas: mapArr(raw.arenas, decodeArena),
    bags: mapArr(raw.bags, decodeBag),
    components: mapArr(raw.components, decodeCompCount),
    totalLive: num(raw.totalLive),
    matched: num(raw.matched),
    offset: num(raw.offset),
    limit: num(raw.limit, 100),
    ents: mapArr(raw.ents, decodeEntSummary),
  };
}

function decodeEntComp(raw: unknown): BridgeEntComponentInfo | null {
  if (!isObj(raw)) return null;

  return {
    name: str(raw.name),
    group: optStr(raw.group),
    storage: str(raw.storage),
    valueType: str(raw.valueType),
    display: str(raw.display),
    value: raw.value,
    editable: bool(raw.editable),
    enumValues: optStrArr(raw.enumValues),
  };
}

export function decodeEntDetail(raw: unknown): BridgeEntDetail | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    id: str(raw.id),
    label: optStr(raw.label),
    kind: optStr(raw.kind),
    subtitle: optStr(raw.subtitle),
    category: optStr(raw.category),
    relevance: num(raw.relevance),
    isPlayer: bool(raw.isPlayer),
    position: numArr(raw.position),
    forward: numArr(raw.forward),
    radius: optNum(raw.radius),
    alive: bool(raw.alive, true),
    arenaName: optStr(raw.arenaName),
    arenaType: optStr(raw.arenaType),
    summary: str(raw.summary),
    bags: strArr(raw.bags),
    componentCount: num(raw.componentCount),
    components: mapArr(raw.components, decodeEntComp),
  };
}
