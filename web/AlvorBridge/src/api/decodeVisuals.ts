import type { BridgeBagInfo } from "../types/ents";
import type { BridgeSpatialCamera, BridgeSpatialEnt, BridgeSpatialLink, BridgeSpatialSnapshot } from "../types/spatial";
import type { BridgeUiNode, BridgeUiSnapshot, BridgeUiSurface } from "../types/ui";
import {
  bool,
  isObj,
  mapArr,
  num,
  optNum,
  optRect4,
  optStr,
  optVec2,
  optVec3,
  readRect4,
  readVec2,
  readVec3,
  str,
  strArr,
} from "./decodeCore";

function decodeBag(raw: unknown): BridgeBagInfo | null {
  if (!isObj(raw)) return null;

  return { type: str(raw.type), count: num(raw.count) };
}

function decodeSpatialCamera(raw: unknown): BridgeSpatialCamera | null {
  if (!isObj(raw)) return null;

  return {
    position: readVec3(raw.position),
    forward: readVec3(raw.forward),
    up: readVec3(raw.up),
    worldUp: readVec3(raw.worldUp),
    fovY: num(raw.fovY),
    viewportWidth: num(raw.viewportWidth),
    viewportHeight: num(raw.viewportHeight),
    playerEntId: optStr(raw.playerEntId),
  };
}

function decodeSpatialLink(raw: unknown): BridgeSpatialLink | null {
  if (!isObj(raw)) return null;

  return { name: str(raw.name), targetId: str(raw.targetId) };
}

function decodeSpatialEnt(raw: unknown): BridgeSpatialEnt | null {
  if (!isObj(raw)) return null;

  return {
    id: str(raw.id),
    label: optStr(raw.label),
    kind: optStr(raw.kind),
    subtitle: optStr(raw.subtitle),
    category: optStr(raw.category),
    relevance: num(raw.relevance),
    isPlayer: bool(raw.isPlayer),
    position: readVec3(raw.position),
    forward: optVec3(raw.forward),
    radius: num(raw.radius, 0.45),
    boxMin: optVec3(raw.boxMin),
    boxMax: optVec3(raw.boxMax),
    distance: num(raw.distance),
    inFrustum: bool(raw.inFrustum),
    screenX: optNum(raw.screenX),
    screenY: optNum(raw.screenY),
    bags: strArr(raw.bags),
    links: mapArr(raw.links, decodeSpatialLink),
  };
}

export function decodeSpatialSnapshot(raw: unknown): BridgeSpatialSnapshot | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    scopeType: str(raw.scopeType),
    scopeLabel: optStr(raw.scopeLabel),
    lifecycle: str(raw.lifecycle),
    hasCamera: bool(raw.hasCamera),
    hasFrameCapture: bool(raw.hasFrameCapture),
    camera: decodeSpatialCamera(raw.camera),
    bags: mapArr(raw.bags, decodeBag),
    categories: strArr(raw.categories),
    totalCount: num(raw.totalCount),
    ents: mapArr(raw.ents, decodeSpatialEnt),
  };
}

function decodeUiNode(raw: unknown): BridgeUiNode | null {
  if (!isObj(raw)) return null;

  return {
    id: str(raw.id),
    parentId: optStr(raw.parentId),
    depth: num(raw.depth),
    drawOrder: num(raw.drawOrder),
    label: str(raw.label),
    kind: str(raw.kind),
    text: optStr(raw.text),
    rect: readRect4(raw.rect),
    screenRect: readRect4(raw.screenRect),
    padding: optRect4(raw.padding),
    margin: optRect4(raw.margin),
    color: optRect4(raw.color),
    layout: optStr(raw.layout),
    alignment: optStr(raw.alignment),
    states: strArr(raw.states),
    childCount: num(raw.childCount),
  };
}

function decodeUiSurface(raw: unknown): BridgeUiSurface | null {
  if (!isObj(raw)) return null;

  return {
    index: num(raw.index),
    name: str(raw.name),
    order: num(raw.order),
    scale: num(raw.scale, 1),
    viewport: readRect4(raw.viewport),
    logicalSize: readVec2(raw.logicalSize),
    nodeCount: num(raw.nodeCount),
    nodes: mapArr(raw.nodes, decodeUiNode),
  };
}

export function decodeUiSnapshot(raw: unknown): BridgeUiSnapshot | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    uiScopeId: num(raw.uiScopeId),
    scopeType: str(raw.scopeType),
    scopeLabel: optStr(raw.scopeLabel),
    lifecycle: str(raw.lifecycle),
    hasUi: bool(raw.hasUi),
    hasFrameCapture: bool(raw.hasFrameCapture),
    canvasWidth: num(raw.canvasWidth, 1280),
    canvasHeight: num(raw.canvasHeight, 720),
    mousePosition: optVec2(raw.mousePosition),
    hoveredEntId: optStr(raw.hoveredEntId),
    focusedEntId: optStr(raw.focusedEntId),
    totalNodes: num(raw.totalNodes),
    surfaces: mapArr(raw.surfaces, decodeUiSurface),
  };
}
