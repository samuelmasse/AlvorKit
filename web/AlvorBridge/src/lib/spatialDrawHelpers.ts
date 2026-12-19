import type { BridgeSpatialCamera, BridgeSpatialEnt, SpatialHit, Vec3 } from "../types/spatial";
import { catColor } from "./format";
import { vAdd, vCross, vDot, vNorm, vScale, vSub, type WorldBasis } from "./math3d";
import type { DrawSegFn, ProjectFn, ViewportRect } from "./spatialTypes";

export interface EdgePip {
  readonly ent: BridgeSpatialEnt;
  readonly ang: number;
  readonly dist: number;
}

export function drawCameraFrustum(
  ctx: CanvasRenderingContext2D,
  cam: BridgeSpatialCamera,
  basis: WorldBasis,
  drawSeg: DrawSegFn,
  project: ProjectFn,
): void {
  const eye = cam.position;
  const fwd = vNorm(cam.forward, basis.fwd);
  const right = vNorm(vCross(fwd, cam.up), basis.right);
  const up = vNorm(vCross(right, fwd), basis.up);
  const fovY = cam.fovY || (70 * Math.PI) / 180;
  const aspect = cam.viewportWidth > 0 && cam.viewportHeight > 0 ? cam.viewportWidth / cam.viewportHeight : 16 / 9;
  const dist = 7.5;
  const halfH = Math.tan(fovY * 0.5) * dist;
  const halfW = halfH * aspect;
  const center = vAdd(eye, vScale(fwd, dist));
  const tl = vAdd(vSub(center, vScale(right, halfW)), vScale(up, halfH));
  const tr = vAdd(vAdd(center, vScale(right, halfW)), vScale(up, halfH));
  const br = vSub(vAdd(center, vScale(right, halfW)), vScale(up, halfH));
  const bl = vSub(vSub(center, vScale(right, halfW)), vScale(up, halfH));

  const gold = "rgba(242, 201, 76, 0.72)";
  const soft = "rgba(242, 201, 76, 0.45)";
  drawSeg(eye, tl, gold, 1.3);
  drawSeg(eye, tr, gold, 1.3);
  drawSeg(eye, br, gold, 1.3);
  drawSeg(eye, bl, gold, 1.3);
  drawSeg(tl, tr, soft, 1.2);
  drawSeg(tr, br, soft, 1.2);
  drawSeg(br, bl, soft, 1.2);
  drawSeg(bl, tl, soft, 1.2);

  const ep = project(eye);

  if (ep) {
    ctx.fillStyle = "#f2c94c";
    ctx.beginPath();
    ctx.arc(ep.x, ep.y, 4, 0, Math.PI * 2);
    ctx.fill();
  }
}

export function drawWireBox(mn: Vec3, mx: Vec3, drawSeg: DrawSegFn, col: string, lw: number): void {
  const c: readonly Vec3[] = [
    [mn[0], mn[1], mn[2]],
    [mx[0], mn[1], mn[2]],
    [mx[0], mx[1], mn[2]],
    [mn[0], mx[1], mn[2]],
    [mn[0], mn[1], mx[2]],
    [mx[0], mn[1], mx[2]],
    [mx[0], mx[1], mx[2]],
    [mn[0], mx[1], mx[2]],
  ];
  const edges: readonly (readonly [number, number])[] = [
    [0, 1],
    [1, 2],
    [2, 3],
    [3, 0],
    [4, 5],
    [5, 6],
    [6, 7],
    [7, 4],
    [0, 4],
    [1, 5],
    [2, 6],
    [3, 7],
  ];

  for (const [i, j] of edges) {
    const ca = c[i];
    const cb = c[j];

    if (ca && cb) drawSeg(ca, cb, col, lw);
  }
}

export function drawGroundGrid(
  ctx: CanvasRenderingContext2D,
  eye: Vec3,
  fwd: Vec3,
  cam: BridgeSpatialCamera,
  basis: WorldBasis,
  vp: ViewportRect,
  h: number,
  project: ProjectFn,
  drawSeg: DrawSegFn,
): void {
  const refCenter = cam.position;
  const floorAlt = vDot(refCenter, basis.up) - 1.5;
  const gridBase = vAdd(
    vAdd(
      vScale(basis.fwd, Math.round(vDot(refCenter, basis.fwd) / 4) * 4),
      vScale(basis.right, Math.round(vDot(refCenter, basis.right) / 4) * 4),
    ),
    vScale(basis.up, floorAlt),
  );

  const horPoint = vAdd(eye, vScale(vNorm(vSub(fwd, vScale(basis.up, vDot(fwd, basis.up))), basis.fwd), 100));
  const horProj = project(horPoint);

  if (horProj && horProj.y >= 0 && horProj.y <= h) {
    ctx.strokeStyle = "rgba(88, 166, 255, 0.16)";
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(vp.x, horProj.y);
    ctx.lineTo(vp.x + vp.w, horProj.y);
    ctx.stroke();
  }

  const half = 12;
  const step = 4;

  for (let i = -half; i <= half; i++) {
    const major = i % 4 === 0;
    const col = major ? "rgba(139, 148, 158, 0.20)" : "rgba(139, 148, 158, 0.09)";
    const a1 = vAdd(gridBase, vAdd(vScale(basis.fwd, i * step), vScale(basis.right, -half * step)));
    const b1 = vAdd(gridBase, vAdd(vScale(basis.fwd, i * step), vScale(basis.right, half * step)));
    drawSeg(a1, b1, col, 1);
    const a2 = vAdd(gridBase, vAdd(vScale(basis.right, i * step), vScale(basis.fwd, -half * step)));
    const b2 = vAdd(gridBase, vAdd(vScale(basis.right, i * step), vScale(basis.fwd, half * step)));
    drawSeg(a2, b2, col, 1);
  }
}

export function drawSpatialLinks(
  ents: readonly BridgeSpatialEnt[],
  byId: ReadonlyMap<string, BridgeSpatialEnt>,
  selectedEntId: string | null,
  hoveredEntId: string | null,
  drawSeg: DrawSegFn,
): void {
  for (const e of ents) {
    if (e.links.length === 0) continue;

    const isFocus = e.id === selectedEntId || e.id === hoveredEntId || e.isPlayer;

    for (const link of e.links) {
      const target = byId.get(link.targetId);

      if (!target) continue;
      if (!isFocus && e.relevance < 750) continue;

      const linkCol = link.name.includes("Target")
        ? isFocus
          ? "rgba(255, 92, 92, 0.85)"
          : "rgba(255, 92, 92, 0.32)"
        : isFocus
          ? "rgba(242, 201, 76, 0.78)"
          : "rgba(78, 161, 255, 0.28)";
      drawSeg(e.position, target.position, linkCol, isFocus ? 1.6 : 1, [4, 4]);
    }
  }
}

export function drawEdgePips(
  ctx: CanvasRenderingContext2D,
  edgePips: readonly EdgePip[],
  vp: ViewportRect,
  hitListOut: SpatialHit[],
): void {
  const cx = vp.x + vp.w * 0.5;
  const cy = vp.y + vp.h * 0.5;
  const rx = vp.w * 0.5 - 14;
  const ry = vp.h * 0.5 - 14;

  for (const pip of edgePips.slice(0, 16)) {
    const cos = Math.cos(pip.ang);
    const sin = Math.sin(pip.ang);
    const scale = Math.min(rx / Math.max(0.001, Math.abs(cos)), ry / Math.max(0.001, Math.abs(sin)));
    const px = cx + cos * scale;
    const py = cy + sin * scale;
    ctx.save();
    ctx.translate(px, py);
    ctx.rotate(pip.ang);
    ctx.fillStyle = catColor(pip.ent.category);
    ctx.beginPath();
    ctx.moveTo(7, 0);
    ctx.lineTo(-4, -4.5);
    ctx.lineTo(-4, 4.5);
    ctx.closePath();
    ctx.fill();
    ctx.restore();
    hitListOut.push({ ent: pip.ent, x: px, y: py, r: 10, depth: pip.dist });
  }
}

export function drawCrosshair(ctx: CanvasRenderingContext2D, vp: ViewportRect): void {
  const cx = vp.x + vp.w * 0.5;
  const cy = vp.y + vp.h * 0.5;
  ctx.strokeStyle = "rgba(255, 255, 255, 0.38)";
  ctx.lineWidth = 1;
  ctx.beginPath();
  ctx.moveTo(cx - 8, cy);
  ctx.lineTo(cx - 3, cy);
  ctx.moveTo(cx + 3, cy);
  ctx.lineTo(cx + 8, cy);
  ctx.moveTo(cx, cy - 8);
  ctx.lineTo(cx, cy - 3);
  ctx.moveTo(cx, cy + 3);
  ctx.lineTo(cx, cy + 8);
  ctx.stroke();
}
