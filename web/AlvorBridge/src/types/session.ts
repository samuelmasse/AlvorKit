export type TopView = "scopes" | "ui" | "actions" | "perf" | "patches" | "json";

export type ExplorerTab = "ents" | "spatial" | "gpu" | "sections" | "services";

export type JsonKind =
  | "entDetail"
  | "ents"
  | "spatial"
  | "ui"
  | "gpu"
  | "section"
  | "perf"
  | "patch"
  | "heartbeat"
  | "actions"
  | "clock"
  | "logs"
  | "services"
  | "scopes"
  | "timeline";

export type ConnStatus = "" | "live" | "down";

export interface BridgeSessionSummary {
  readonly protocolVersion: number;
  readonly sessionId: string;
  readonly name: string;
  readonly processId: number;
  readonly port: number;
  readonly url: string;
  readonly startedUtc: string;
  readonly hasClock: boolean;
  readonly hasActions: boolean;
  readonly hasPatch: boolean;
  readonly hasUi: boolean;
}

export interface BridgeScopeNode {
  readonly id: number;
  readonly parentId: number | null;
  readonly scopeType: string;
  readonly attributeType: string | null;
  readonly label: string | null;
  readonly lifecycle: string;
  readonly createdRevision: number;
  readonly changedRevision: number;
  readonly serviceCount: number;
  readonly entCount: number;
}

export interface BridgeScopeGraph {
  readonly revision: number;
  readonly rootId: number;
  readonly nodes: readonly BridgeScopeNode[];
}

export interface BridgeServiceDependency {
  readonly parameterName: string;
  readonly parameterType: string;
  readonly resolvedType: string | null;
  readonly ownerScopeId: number | null;
}

export interface BridgeServiceInfo {
  readonly implementationType: string;
  readonly role: string;
  readonly summary: string | null;
  readonly aliases: readonly string[];
  readonly dependencies: readonly BridgeServiceDependency[];
}

export interface BridgeScopeServices {
  readonly scopeId: number;
  readonly scopeType: string;
  readonly scopeLabel: string | null;
  readonly lifecycle: string;
  readonly count: number;
  readonly services: readonly BridgeServiceInfo[];
}

export interface OrderedScopeNode {
  readonly node: BridgeScopeNode;
  readonly depth: number;
}
