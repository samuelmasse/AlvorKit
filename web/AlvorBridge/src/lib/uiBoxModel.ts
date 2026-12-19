import type { UiHitBox } from "../types/ui";

export function drawUiBoxModelOverlay(
  ctx: CanvasRenderingContext2D,
  entry: UiHitBox,
  canvasScale: number,
  isSelected: boolean,
): void {
  const { surface, node, x, y, w, h } = entry;
  const surfScale = (surface.scale || 1) * canvasScale;

  ctx.save();

  if (node.margin) {
    const ml = node.margin[0] * surfScale;
    const mt = node.margin[1] * surfScale;
    const mr = node.margin[2] * surfScale;
    const mb = node.margin[3] * surfScale;
    ctx.fillStyle = "rgba(246, 178, 107, 0.28)";
    if (mt > 0) ctx.fillRect(x - ml, y - mt, w + ml + mr, mt);
    if (mb > 0) ctx.fillRect(x - ml, y + h, w + ml + mr, mb);
    if (ml > 0) ctx.fillRect(x - ml, y, ml, h);
    if (mr > 0) ctx.fillRect(x + w, y, mr, h);
  }

  if (node.padding) {
    const pl = node.padding[0] * surfScale;
    const pt = node.padding[1] * surfScale;
    const pr = node.padding[2] * surfScale;
    const pb = node.padding[3] * surfScale;
    ctx.fillStyle = "rgba(147, 196, 125, 0.30)";
    if (pt > 0) ctx.fillRect(x, y, w, Math.min(h, pt));
    if (pb > 0) ctx.fillRect(x, Math.max(y, y + h - pb), w, Math.min(h, pb));
    if (pl > 0) ctx.fillRect(x, y + pt, Math.min(w, pl), Math.max(0, h - pt - pb));
    if (pr > 0) ctx.fillRect(Math.max(x, x + w - pr), y + pt, Math.min(w, pr), Math.max(0, h - pt - pb));
  }

  ctx.fillStyle = isSelected ? "rgba(88, 166, 255, 0.16)" : "rgba(242, 201, 76, 0.14)";
  ctx.fillRect(x, y, w, h);
  ctx.strokeStyle = isSelected ? "#58a6ff" : "#f2c94c";
  ctx.lineWidth = isSelected ? 2 : 1.6;
  ctx.strokeRect(x + 0.5, y + 0.5, Math.max(0, w - 1), Math.max(0, h - 1));

  const r = node.rect;
  const tagText = `${node.kind} ${node.label} · ${Math.round(r[2])}×${Math.round(r[3])} @ (${Math.round(r[0])},${Math.round(r[1])})`;
  ctx.font = "600 11px ui-monospace, Consolas, monospace";
  const tw = Math.min(340, ctx.measureText(tagText).width + 12);
  const th = 19;
  const tx = Math.max(4, Math.min(ctx.canvas.clientWidth - tw - 4, x));
  const ty = y - th - 4 >= 4 ? y - th - 4 : Math.min(ctx.canvas.clientHeight - th - 4, y + h + 4);
  ctx.fillStyle = isSelected ? "rgba(23, 42, 69, 0.94)" : "rgba(13, 17, 23, 0.92)";
  ctx.strokeStyle = isSelected ? "#58a6ff" : "#f2c94c";
  ctx.lineWidth = 1;
  ctx.beginPath();
  ctx.roundRect(tx, ty, tw, th, 4);
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = "#e6edf3";
  ctx.fillText(tagText, tx + 6, ty + 13, tw - 12);
  ctx.restore();
}
