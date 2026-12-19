export type UiLayoutMode = "split" | "canvas" | "tree";

export type Rect4 = readonly [number, number, number, number];
export type Vec2Tuple = readonly [number, number];

export interface BridgeUiNode {
  readonly id: string;
  readonly parentId: string | null;
  readonly depth: number;
  readonly drawOrder: number;
  readonly label: string;
  readonly kind: string;
  readonly text: string | null;
  readonly rect: Rect4;
  readonly screenRect: Rect4;
  readonly padding: Rect4 | null;
  readonly margin: Rect4 | null;
  readonly color: Rect4 | null;
  readonly layout: string | null;
  readonly alignment: string | null;
  readonly states: readonly string[];
  readonly childCount: number;
}

export interface BridgeUiSurface {
  readonly index: number;
  readonly name: string;
  readonly order: number;
  readonly scale: number;
  readonly viewport: Rect4;
  readonly logicalSize: Vec2Tuple;
  readonly nodeCount: number;
  readonly nodes: readonly BridgeUiNode[];
}

export interface BridgeUiSnapshot {
  readonly scopeId: number;
  readonly uiScopeId: number;
  readonly scopeType: string;
  readonly scopeLabel: string | null;
  readonly lifecycle: string;
  readonly hasUi: boolean;
  readonly hasFrameCapture: boolean;
  readonly canvasWidth: number;
  readonly canvasHeight: number;
  readonly mousePosition: Vec2Tuple | null;
  readonly hoveredEntId: string | null;
  readonly focusedEntId: string | null;
  readonly totalNodes: number;
  readonly surfaces: readonly BridgeUiSurface[];
}

export interface UiHitBox {
  readonly surface: BridgeUiSurface;
  readonly node: BridgeUiNode;
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}
