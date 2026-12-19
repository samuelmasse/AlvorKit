import type {
  BridgeActionInfo,
  BridgeActionParam,
  BridgeActionResult,
  BridgeClockState,
  BridgeGpuLayerInfo,
  BridgeGpuSnapshot,
  BridgeGpuTotals,
  BridgeHeartbeatSnapshot,
  BridgePerfSample,
  BridgePerfSnapshot,
  BridgePerfSummary,
  BridgeSectionData,
} from "../types/telemetry";
import { bool, isObj, mapArr, num, optStr, optStrArr, str } from "./decodeCore";

export function decodeClockState(raw: unknown): BridgeClockState | null {
  if (!isObj(raw)) return null;

  return {
    available: bool(raw.available),
    paused: bool(raw.paused),
    timeScale: num(raw.timeScale, 1),
    tickCount: num(raw.tickCount),
    simulationSeconds: num(raw.simulationSeconds),
  };
}

function decodeGpuTotals(raw: unknown): BridgeGpuTotals {
  const obj = isObj(raw) ? raw : {};

  return {
    textures: num(obj.textures),
    buffers: num(obj.buffers),
    vertexArrays: num(obj.vertexArrays),
    framebuffers: num(obj.framebuffers),
    renderbuffers: num(obj.renderbuffers),
    samplers: num(obj.samplers),
    shaders: num(obj.shaders),
    programs: num(obj.programs),
    queries: num(obj.queries),
    programPipelines: num(obj.programPipelines),
    transformFeedbacks: num(obj.transformFeedbacks),
    syncs: num(obj.syncs),
    total: num(obj.total),
  };
}

function decodeGpuLayer(raw: unknown): BridgeGpuLayerInfo | null {
  if (!isObj(raw)) return null;

  return { name: str(raw.name), parent: optStr(raw.parent), ...decodeGpuTotals(raw) };
}

export function decodeGpuSnapshot(raw: unknown): BridgeGpuSnapshot | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    scopeType: str(raw.scopeType),
    scopeLabel: optStr(raw.scopeLabel),
    totals: decodeGpuTotals(raw.totals),
    layers: mapArr(raw.layers, decodeGpuLayer),
  };
}

export function decodeSectionData(raw: unknown): BridgeSectionData | null {
  if (!isObj(raw)) return null;

  return {
    scopeId: num(raw.scopeId),
    name: str(raw.name),
    title: str(raw.title),
    kind: str(raw.kind),
    payload: raw.payload,
  };
}

function decodeActionParam(raw: unknown): BridgeActionParam | null {
  if (!isObj(raw)) return null;

  return {
    name: str(raw.name),
    type: str(raw.type, "string"),
    required: bool(raw.required),
    description: optStr(raw.description),
    options: optStrArr(raw.options),
  };
}

function decodeActionInfo(raw: unknown): BridgeActionInfo | null {
  if (!isObj(raw)) return null;

  return {
    name: str(raw.name),
    description: str(raw.description),
    category: optStr(raw.category),
    params: mapArr(raw.params, decodeActionParam),
  };
}

export function decodeActionsList(raw: unknown): BridgeActionInfo[] {
  if (!isObj(raw)) return [];

  return mapArr(raw.actions, decodeActionInfo);
}

export function decodeActionResult(raw: unknown): BridgeActionResult | null {
  if (!isObj(raw)) return null;

  return { ok: bool(raw.ok, true), message: optStr(raw.message), data: raw.data };
}

function decodePerfSample(raw: unknown): BridgePerfSample | null {
  if (!isObj(raw)) return null;

  return {
    frameIndex: num(raw.frameIndex),
    timestampMs: num(raw.timestampMs),
    frameMs: num(raw.frameMs),
    updateMs: num(raw.updateMs),
    renderMs: num(raw.renderMs),
    audioMs: num(raw.audioMs),
    gen0: num(raw.gen0),
    gen1: num(raw.gen1),
    gen2: num(raw.gen2),
    managedBytes: num(raw.managedBytes),
    allocBytes: num(raw.allocBytes),
  };
}

function decodePerfSummary(raw: unknown): BridgePerfSummary {
  const obj = isObj(raw) ? raw : {};

  return {
    fps: num(obj.fps),
    avgFrameMs: num(obj.avgFrameMs),
    p95FrameMs: num(obj.p95FrameMs),
    maxFrameMs: num(obj.maxFrameMs),
    avgUpdateMs: num(obj.avgUpdateMs),
    avgRenderMs: num(obj.avgRenderMs),
    avgAudioMs: num(obj.avgAudioMs),
    gen0Total: num(obj.gen0Total),
    gen1Total: num(obj.gen1Total),
    gen2Total: num(obj.gen2Total),
    managedBytes: num(obj.managedBytes),
    avgAllocKb: num(obj.avgAllocKb),
  };
}

export function decodePerfSnapshot(raw: unknown): BridgePerfSnapshot | null {
  if (!isObj(raw)) return null;

  return {
    capacity: num(raw.capacity),
    sampleCount: num(raw.sampleCount),
    summary: decodePerfSummary(raw.summary),
    extra: isObj(raw.extra) ? raw.extra : null,
    samples: mapArr(raw.samples, decodePerfSample),
  };
}

export function decodeHeartbeat(raw: unknown): BridgeHeartbeatSnapshot | null {
  if (!isObj(raw)) return null;

  return {
    enabled: bool(raw.enabled),
    isFrozen: bool(raw.isFrozen),
    frameCount: num(raw.frameCount),
    heartbeatAgeMs: num(raw.heartbeatAgeMs),
    thresholdMs: num(raw.thresholdMs),
    inspectorAlive: bool(raw.inspectorAlive),
    inspectionRunning: bool(raw.inspectionRunning),
  };
}
