import type { BridgeUiNode, BridgeUiSnapshot, BridgeUiSurface, UiHitBox } from "../types/ui";

export function isUiNodeEmpty(node: BridgeUiNode): boolean {
  const w = node.rect[2];
  const h = node.rect[3];

  if (w <= 0.01 || h <= 0.01) return true;
  if (node.kind === "Box" && !node.text && node.states.length === 0 && node.childCount === 0) return true;

  return false;
}

export function activeUiSurfaces(uiData: BridgeUiSnapshot | null, surfaceFilter: number): readonly BridgeUiSurface[] {
  if (!uiData) return [];
  if (surfaceFilter < 0) return uiData.surfaces;

  return uiData.surfaces.filter((s) => s.index === surfaceFilter);
}

export function findUiNodeById(
  uiData: BridgeUiSnapshot | null,
  entId: string | null,
): { readonly surface: BridgeUiSurface; readonly node: BridgeUiNode } | null {
  if (!uiData || !entId) return null;

  for (const s of uiData.surfaces) {
    for (const n of s.nodes) {
      if (n.id === entId) return { surface: s, node: n };
    }
  }

  return null;
}

export function pickUiHits(
  canvas: HTMLCanvasElement,
  hitBoxes: readonly UiHitBox[],
  clientX: number,
  clientY: number,
): UiHitBox[] {
  const rect = canvas.getBoundingClientRect();
  const x = clientX - rect.left;
  const y = clientY - rect.top;
  const hits: UiHitBox[] = [];

  for (let i = hitBoxes.length - 1; i >= 0; i--) {
    const b = hitBoxes[i];

    if (b && x >= b.x && x <= b.x + b.w && y >= b.y && y <= b.y + b.h) {
      hits.push(b);
    }
  }

  hits.sort((a, b) => {
    const aLeaf = a.node.kind !== "Root" && a.node.kind !== "Container" ? 0 : 1;
    const bLeaf = b.node.kind !== "Root" && b.node.kind !== "Container" ? 0 : 1;

    if (aLeaf !== bLeaf) return aLeaf - bLeaf;

    const areaDiff = a.w * a.h - b.w * b.h;

    if (Math.abs(areaDiff) > 4) return areaDiff;

    return b.node.depth - a.node.depth || b.node.drawOrder - a.node.drawOrder;
  });

  return hits;
}

export function collectCollapsibleUiIds(uiData: BridgeUiSnapshot | null): Set<string> {
  const collapsed = new Set<string>();

  if (!uiData) return collapsed;

  for (const s of uiData.surfaces) {
    for (const n of s.nodes) {
      if (n.depth > 0 && n.childCount > 0) collapsed.add(n.id);
    }
  }

  return collapsed;
}
