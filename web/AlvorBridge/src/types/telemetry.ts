export interface BridgeClockState {
  readonly available: boolean;
  readonly paused: boolean;
  readonly timeScale: number;
  readonly tickCount: number;
  readonly simulationSeconds: number;
}

export interface BridgeClockCommand {
  readonly paused?: boolean;
  readonly timeScale?: number;
  readonly stepTicks?: number;
}

export interface BridgeGpuLayerInfo {
  readonly name: string;
  readonly parent: string | null;
  readonly textures: number;
  readonly buffers: number;
  readonly vertexArrays: number;
  readonly framebuffers: number;
  readonly renderbuffers: number;
  readonly samplers: number;
  readonly shaders: number;
  readonly programs: number;
  readonly queries: number;
  readonly programPipelines: number;
  readonly transformFeedbacks: number;
  readonly syncs: number;
  readonly total: number;
}

export interface BridgeGpuTotals {
  readonly textures: number;
  readonly buffers: number;
  readonly vertexArrays: number;
  readonly framebuffers: number;
  readonly renderbuffers: number;
  readonly samplers: number;
  readonly shaders: number;
  readonly programs: number;
  readonly queries: number;
  readonly programPipelines: number;
  readonly transformFeedbacks: number;
  readonly syncs: number;
  readonly total: number;
}

export interface BridgeGpuSnapshot {
  readonly scopeId: number;
  readonly scopeType: string;
  readonly scopeLabel: string | null;
  readonly totals: BridgeGpuTotals;
  readonly layers: readonly BridgeGpuLayerInfo[];
}

export interface BridgeSectionData {
  readonly scopeId: number;
  readonly name: string;
  readonly title: string;
  readonly kind: string;
  readonly payload: unknown;
}

export interface BridgeActionParam {
  readonly name: string;
  readonly type: string;
  readonly required: boolean;
  readonly description: string | null;
  readonly options: readonly string[] | null;
}

export interface BridgeActionInfo {
  readonly name: string;
  readonly description: string;
  readonly category: string | null;
  readonly params: readonly BridgeActionParam[];
}

export interface BridgeActionResult {
  readonly ok: boolean;
  readonly message: string | null;
  readonly data: unknown;
}

export interface ActionOutputEntry {
  readonly ok: boolean;
  readonly text: string;
}

export interface BridgePerfSample {
  readonly frameIndex: number;
  readonly timestampMs: number;
  readonly frameMs: number;
  readonly updateMs: number;
  readonly renderMs: number;
  readonly audioMs: number;
  readonly gen0: number;
  readonly gen1: number;
  readonly gen2: number;
  readonly managedBytes: number;
  readonly allocBytes: number;
}

export interface BridgePerfSummary {
  readonly fps: number;
  readonly avgFrameMs: number;
  readonly p95FrameMs: number;
  readonly maxFrameMs: number;
  readonly avgUpdateMs: number;
  readonly avgRenderMs: number;
  readonly avgAudioMs: number;
  readonly gen0Total: number;
  readonly gen1Total: number;
  readonly gen2Total: number;
  readonly managedBytes: number;
  readonly avgAllocKb: number;
}

export interface BridgePerfSnapshot {
  readonly capacity: number;
  readonly sampleCount: number;
  readonly summary: BridgePerfSummary;
  readonly extra: Readonly<Record<string, unknown>> | null;
  readonly samples: readonly BridgePerfSample[];
}

export interface BridgeHeartbeatSnapshot {
  readonly enabled: boolean;
  readonly isFrozen: boolean;
  readonly frameCount: number;
  readonly heartbeatAgeMs: number;
  readonly thresholdMs: number;
  readonly inspectorAlive: boolean;
  readonly inspectionRunning: boolean;
}

export interface BridgeScopeEvent {
  readonly sequence: number;
  readonly timestampUtc: string;
  readonly revision: number;
  readonly category: string;
  readonly kind: string;
  readonly scopeId: number;
  readonly parentId: number | null;
  readonly scopeType: string;
  readonly label: string | null;
  readonly serviceType: string | null;
  readonly durationMs: number | null;
}

export interface BridgeScopeEventPage {
  readonly latestSequence: number;
  readonly oldestSequence: number;
  readonly capacity: number;
  readonly events: readonly BridgeScopeEvent[];
}

export interface BridgeLogEntry {
  readonly sequence: number;
  readonly timestampUtc: string;
  readonly level: string;
  readonly levelRank: number;
  readonly file: string | null;
  readonly line: number | null;
  readonly message: string;
}

export interface BridgeLogPage {
  readonly latestSequence: number;
  readonly oldestSequence: number;
  readonly capacity: number;
  readonly entries: readonly BridgeLogEntry[];
}
