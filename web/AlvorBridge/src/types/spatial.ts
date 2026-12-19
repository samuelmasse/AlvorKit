import type { BridgeBagInfo } from "./ents";

export type Vec3 = readonly [number, number, number];

export type SpatialMode = "pov" | "freecam" | "top";

export interface BridgeSpatialCamera {
  readonly position: Vec3;
  readonly forward: Vec3;
  readonly up: Vec3;
  readonly worldUp: Vec3;
  readonly fovY: number;
  readonly viewportWidth: number;
  readonly viewportHeight: number;
  readonly playerEntId: string | null;
}

export interface BridgeSpatialLink {
  readonly name: string;
  readonly targetId: string;
}

export interface BridgeSpatialEnt {
  readonly id: string;
  readonly label: string | null;
  readonly kind: string | null;
  readonly subtitle: string | null;
  readonly category: string | null;
  readonly relevance: number;
  readonly isPlayer: boolean;
  readonly position: Vec3;
  readonly forward: Vec3 | null;
  readonly radius: number;
  readonly boxMin: Vec3 | null;
  readonly boxMax: Vec3 | null;
  readonly distance: number;
  readonly inFrustum: boolean;
  readonly screenX: number | null;
  readonly screenY: number | null;
  readonly bags: readonly string[];
  readonly links: readonly BridgeSpatialLink[];
}

export interface BridgeSpatialSnapshot {
  readonly scopeId: number;
  readonly scopeType: string;
  readonly scopeLabel: string | null;
  readonly lifecycle: string;
  readonly hasCamera: boolean;
  readonly hasFrameCapture: boolean;
  readonly camera: BridgeSpatialCamera | null;
  readonly bags: readonly BridgeBagInfo[];
  readonly categories: readonly string[];
  readonly totalCount: number;
  readonly ents: readonly BridgeSpatialEnt[];
}

export interface FreeCamState {
  initialized: boolean;
  pos: Vec3;
  yaw: number;
  pitch: number;
  speed: number;
}

export interface TopCamState {
  panX: number;
  panY: number;
  scale: number;
}

export interface SpatialHit {
  readonly ent: BridgeSpatialEnt;
  readonly x: number;
  readonly y: number;
  readonly r: number;
  readonly depth: number;
}

export interface SpatialController {
  readonly spatialData: BridgeSpatialSnapshot | null;
  readonly mode: SpatialMode;
  readonly showFrame: boolean;
  readonly frameWidth: number;
  readonly frameOpacity: number;
  readonly showLinks: boolean;
  readonly showProps: boolean;
  readonly hiddenCats: ReadonlySet<string>;
  readonly rateMs: number;
  readonly freeCamRef: { current: FreeCamState };
  readonly topCamRef: { current: TopCamState };
  readonly frameImgRef: { current: HTMLImageElement | null };
  readonly frameReadyRef: { current: boolean };
  readonly setMode: (next: SpatialMode) => void;
  readonly setShowFrame: (next: boolean) => void;
  readonly setFrameWidth: (width: number) => void;
  readonly setFrameOpacity: (opacity: number) => void;
  readonly setShowLinks: (next: boolean) => void;
  readonly setShowProps: (next: boolean) => void;
  readonly toggleCategory: (cat: string) => void;
  readonly setRateMs: (ms: number) => void;
  readonly refreshSpatial: (overrideProps?: boolean) => void;
  readonly refreshFrame: (overrideWidth?: number) => void;
  readonly focusEnt: (entId: string | null) => void;
  readonly resetCamera: (offsetBack?: boolean) => void;
  readonly locateEnt: (entId: string) => void;
  readonly resetSpatial: () => void;
}
