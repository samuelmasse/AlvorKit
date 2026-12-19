import type { SpatialHit } from "../types/spatial";

export function pickSpatialEnt(
  canvas: HTMLCanvasElement,
  hitList: readonly SpatialHit[],
  clientX: number,
  clientY: number,
): SpatialHit | null {
  const rect = canvas.getBoundingClientRect();
  const x = clientX - rect.left;
  const y = clientY - rect.top;
  let best: SpatialHit | null = null;
  let bestScore = Infinity;

  for (const h of hitList) {
    const d = Math.hypot(x - h.x, y - h.y);

    if (d <= h.r) {
      const score = d - h.ent.relevance * 0.004;

      if (score < bestScore) {
        bestScore = score;
        best = h;
      }
    }
  }

  return best;
}

export function clampTooltipPosition(
  wrap: HTMLElement,
  clientX: number,
  clientY: number,
  maxWidth: number,
  maxHeight: number,
): { readonly left: number; readonly top: number } {
  const rect = wrap.getBoundingClientRect();

  return {
    left: Math.min(rect.width - maxWidth, Math.max(8, clientX - rect.left + 14)),
    top: Math.min(rect.height - maxHeight, Math.max(8, clientY - rect.top + 14)),
  };
}
