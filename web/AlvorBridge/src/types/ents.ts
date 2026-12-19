export type JsonValue = null | boolean | number | string | readonly JsonValue[] | { readonly [key: string]: JsonValue };

export interface BridgeArenaInfo {
  readonly name: string;
  readonly type: string;
  readonly isAlive: boolean;
  readonly allocated: number;
}

export interface BridgeBagInfo {
  readonly type: string;
  readonly count: number;
}

export interface BridgeComponentCount {
  readonly name: string;
  readonly storage: string;
  readonly count: number;
}

export interface BridgeSectionInfo {
  readonly name: string;
  readonly title: string;
  readonly kind: string;
}

export interface BridgeEntSummary {
  readonly id: string;
  readonly label: string | null;
  readonly kind: string | null;
  readonly subtitle: string | null;
  readonly category: string | null;
  readonly relevance: number;
  readonly isPlayer: boolean;
  readonly distance: number | null;
  readonly arenaName: string | null;
  readonly arenaType: string | null;
  readonly summary: string;
  readonly componentCount: number;
  readonly components: readonly string[];
  readonly bags: readonly string[];
}

export interface BridgeScopeEnts {
  readonly scopeId: number;
  readonly scopeType: string;
  readonly scopeLabel: string | null;
  readonly lifecycle: string;
  readonly playerEntId: string | null;
  readonly hasSpatial: boolean;
  readonly hasUi: boolean;
  readonly hasFrameCapture: boolean;
  readonly hasGpu: boolean;
  readonly sections: readonly BridgeSectionInfo[];
  readonly categories: readonly string[];
  readonly arenas: readonly BridgeArenaInfo[];
  readonly bags: readonly BridgeBagInfo[];
  readonly components: readonly BridgeComponentCount[];
  readonly totalLive: number;
  readonly matched: number;
  readonly offset: number;
  readonly limit: number;
  readonly ents: readonly BridgeEntSummary[];
}

export interface BridgeEntComponentInfo {
  readonly name: string;
  readonly group: string | null;
  readonly storage: string;
  readonly valueType: string;
  readonly display: string;
  readonly value: unknown;
  readonly editable: boolean;
  readonly enumValues: readonly string[] | null;
}

export interface BridgeEntDetail {
  readonly scopeId: number;
  readonly id: string;
  readonly label: string | null;
  readonly kind: string | null;
  readonly subtitle: string | null;
  readonly category: string | null;
  readonly relevance: number;
  readonly isPlayer: boolean;
  readonly position: readonly number[] | null;
  readonly forward: readonly number[] | null;
  readonly radius: number | null;
  readonly alive: boolean;
  readonly arenaName: string | null;
  readonly arenaType: string | null;
  readonly summary: string;
  readonly bags: readonly string[];
  readonly componentCount: number;
  readonly components: readonly BridgeEntComponentInfo[];
}

export interface EntHistoryEntry {
  readonly scopeId: number;
  readonly entId: string;
}

export type EntSortMode = "relevance" | "distance" | "id";

export interface Vec2Value {
  readonly kind: "vec2";
  readonly x: number;
  readonly y: number;
}

export interface Vec3Value {
  readonly kind: "vec3";
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

export interface Vec4Value {
  readonly kind: "vec4" | "quat";
  readonly x: number;
  readonly y: number;
  readonly z: number;
  readonly w: number;
}

export interface Mat4Value {
  readonly kind: "mat4";
  readonly translation: unknown;
}

export interface BoxValue {
  readonly kind: "box2" | "box3";
  readonly min: unknown;
  readonly max: unknown;
}

export interface EntRefValue {
  readonly kind: "ent";
  readonly alive?: boolean;
  readonly id?: string;
  readonly label?: string;
  readonly entKind?: string;
  readonly summary?: string;
}

export interface EntArrayValue {
  readonly kind: "entArray";
  readonly items: readonly unknown[];
  readonly count: number;
  readonly truncated: boolean;
}

export interface EntHandleValue {
  readonly kind: "entHandle";
  readonly summary?: string;
}
