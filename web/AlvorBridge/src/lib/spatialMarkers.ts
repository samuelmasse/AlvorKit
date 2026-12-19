import type { BridgeSpatialEnt } from "../types/spatial";
import { formatDist } from "./format";
import type { ProjectedPoint } from "./spatialTypes";

export interface LabelBox {
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}

export function drawEntMarker(
  ctx: CanvasRenderingContext2D,
  e: BridgeSpatialEnt,
  p: ProjectedPoint,
  sr: number,
  col: string,
  isSel: boolean,
  isHov: boolean,
): void {
  ctx.save();
  ctx.strokeStyle = isSel ? "#ffffff" : col;
  ctx.fillStyle = col;
  ctx.lineWidth = isSel ? 2.4 : isHov ? 2 : e.relevance >= 700 ? 1.6 : 1.1;

  if (e.isPlayer) {
    ctx.beginPath();
    ctx.arc(p.x, p.y, sr, 0, Math.PI * 2);
    ctx.stroke();
    ctx.beginPath();
    ctx.arc(p.x, p.y, Math.max(4, sr * 0.45), 0, Math.PI * 2);
    ctx.fill();
  } else if (e.category === "enemy") {
    ctx.beginPath();
    ctx.moveTo(p.x, p.y - sr);
    ctx.lineTo(p.x + sr, p.y);
    ctx.lineTo(p.x, p.y + sr);
    ctx.lineTo(p.x - sr, p.y);
    ctx.closePath();
    ctx.fillStyle = isSel ? "rgba(255, 92, 92, 0.35)" : "rgba(255, 92, 92, 0.16)";
    ctx.fill();
    ctx.stroke();
  } else if (e.category === "prop") {
    ctx.globalAlpha = isSel || isHov ? 1 : 0.55;
    ctx.beginPath();
    ctx.arc(p.x, p.y, sr, 0, Math.PI * 2);
    ctx.fill();
    if (isSel || isHov) ctx.stroke();
  } else {
    ctx.beginPath();
    ctx.arc(p.x, p.y, sr, 0, Math.PI * 2);
    ctx.fillStyle = isSel ? "rgba(255,255,255,0.18)" : "rgba(9, 13, 20, 0.35)";
    ctx.fill();
    ctx.stroke();
    ctx.beginPath();
    ctx.arc(p.x, p.y, 2.5, 0, Math.PI * 2);
    ctx.fillStyle = col;
    ctx.fill();
  }

  if (isSel || isHov) {
    ctx.strokeStyle = isSel ? "#58a6ff" : "rgba(255,255,255,0.75)";
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.arc(p.x, p.y, sr + 5, 0, Math.PI * 2);
    ctx.stroke();
  }

  ctx.restore();
}

export function drawEntLabel(
  ctx: CanvasRenderingContext2D,
  e: BridgeSpatialEnt,
  p: ProjectedPoint,
  sr: number,
  depth: number,
  col: string,
  isSel: boolean,
  isHov: boolean,
  labelBoxes: LabelBox[],
): void {
  const text = `${e.isPlayer ? "★ " : ""}${e.label || e.kind || e.id} ${formatDist(depth)}`;
  ctx.font = `${isSel || isHov ? "600 " : ""}11px ui-monospace, Consolas, monospace`;
  const tw = ctx.measureText(text).width + 10;
  const th = 17;
  const lx = Math.round(p.x - tw * 0.5);
  const ly = Math.round(p.y - sr - th - 5);
  const overlaps =
    !isSel &&
    !isHov &&
    labelBoxes.some((b) => lx < b.x + b.w + 3 && lx + tw + 3 > b.x && ly < b.y + b.h + 2 && ly + th + 2 > b.y);

  if (overlaps) return;

  labelBoxes.push({ x: lx, y: ly, w: tw, h: th });
  ctx.save();
  ctx.fillStyle = isSel ? "rgba(23, 42, 69, 0.92)" : "rgba(13, 17, 23, 0.78)";
  ctx.strokeStyle = isSel ? "#58a6ff" : col;
  ctx.lineWidth = 1;
  ctx.beginPath();
  ctx.roundRect(lx, ly, tw, th, 4);
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = "#e6edf3";
  ctx.fillText(text, lx + 5, ly + 12);
  ctx.restore();
}
