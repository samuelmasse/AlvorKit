import type { BridgeSpatialEnt, Vec3 } from "../types/spatial";
import { catColor } from "./format";
import { vCross, vDot, vNorm, vScale, vSub, worldBasis } from "./math3d";
import { isSpatialEntVisible, type SpatialSceneInput } from "./spatialTypes";

export function drawSpatialTopDown(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  input: SpatialSceneInput,
): string {
  const cam = input.spatialData.camera;

  if (!cam) return "";

  const basis = worldBasis(cam.worldUp);
  const cx = w * 0.5 + input.topCam.panX;
  const cy = h * 0.5 + input.topCam.panY;
  const scale = input.topCam.scale;
  const fwdHoriz = vNorm(vSub(cam.forward, vScale(basis.up, vDot(cam.forward, basis.up))), basis.fwd);
  const rightHoriz = vNorm(vCross(fwdHoriz, basis.up), basis.right);

  const camPos = cam.position;

  function toMap(pt: Vec3): { readonly x: number; readonly y: number } {
    const rel = vSub(pt, camPos);

    return {
      x: cx + vDot(rel, rightHoriz) * scale,
      y: cy - vDot(rel, fwdHoriz) * scale,
    };
  }

  ctx.save();
  ctx.font = "10px ui-monospace, Consolas, monospace";

  for (const meters of [10, 25, 50, 100]) {
    const r = meters * scale;

    if (r < 18 || r > Math.max(w, h) * 1.4) continue;

    ctx.strokeStyle = "rgba(139, 148, 158, 0.16)";
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.stroke();
    ctx.fillStyle = "rgba(139, 148, 158, 0.55)";
    ctx.fillText(`${meters}m`, cx + 4, cy - r + 11);
  }

  const fovY = cam.fovY || (70 * Math.PI) / 180;
  const aspect = cam.viewportWidth > 0 && cam.viewportHeight > 0 ? cam.viewportWidth / cam.viewportHeight : 16 / 9;
  const halfH = Math.atan(Math.tan(fovY * 0.5) * aspect);
  const coneR = Math.min(Math.max(w, h), 45 * scale);
  ctx.fillStyle = "rgba(242, 201, 76, 0.09)";
  ctx.strokeStyle = "rgba(242, 201, 76, 0.45)";
  ctx.beginPath();
  ctx.moveTo(cx, cy);
  ctx.arc(cx, cy, coneR, -Math.PI * 0.5 - halfH, -Math.PI * 0.5 + halfH);
  ctx.closePath();
  ctx.fill();
  ctx.stroke();
  ctx.restore();

  const ents = input.spatialData.ents.filter((e) => isSpatialEntVisible(e, input.showProps, input.hiddenCats));
  const byId = new Map<string, BridgeSpatialEnt>();

  for (const e of input.spatialData.ents) byId.set(e.id, e);

  if (input.showLinks) {
    ctx.save();
    ctx.setLineDash([4, 4]);

    for (const e of ents) {
      if (e.links.length === 0) continue;

      const isFocus = e.id === input.selectedEntId || e.id === input.hoveredEntId || e.isPlayer;

      if (!isFocus && e.relevance < 750) continue;

      const a = toMap(e.position);

      for (const link of e.links) {
        const target = byId.get(link.targetId);

        if (!target) continue;

        const b = toMap(target.position);
        ctx.strokeStyle = link.name.includes("Target") ? "rgba(255, 92, 92, 0.65)" : "rgba(242, 201, 76, 0.55)";
        ctx.lineWidth = isFocus ? 1.5 : 1;
        ctx.beginPath();
        ctx.moveTo(a.x, a.y);
        ctx.lineTo(b.x, b.y);
        ctx.stroke();
      }
    }

    ctx.restore();
  }

  const ordered = [...ents].sort((a, b) => a.relevance - b.relevance);

  for (const e of ordered) {
    const p = toMap(e.position);

    if (p.x < -30 || p.x > w + 30 || p.y < -30 || p.y > h + 30) continue;

    const isSel = e.id === input.selectedEntId;
    const isHov = e.id === input.hoveredEntId;
    const col = catColor(e.category);
    const r = e.isPlayer ? 7 : e.category === "prop" ? 3 : Math.max(4.5, Math.min(14, (e.radius || 0.5) * scale));

    if (e.forward && e.category !== "prop") {
      const fx = vDot(e.forward, rightHoriz);
      const fy = -vDot(e.forward, fwdHoriz);
      const fl = Math.hypot(fx, fy);

      if (fl > 0.05) {
        ctx.strokeStyle = col;
        ctx.lineWidth = 1.4;
        ctx.beginPath();
        ctx.moveTo(p.x, p.y);
        ctx.lineTo(p.x + (fx / fl) * (r + 8), p.y + (fy / fl) * (r + 8));
        ctx.stroke();
      }
    }

    ctx.fillStyle = col;
    ctx.strokeStyle = isSel ? "#ffffff" : col;
    ctx.lineWidth = isSel ? 2.2 : 1.2;
    ctx.beginPath();
    ctx.arc(p.x, p.y, r, 0, Math.PI * 2);
    ctx.fill();

    if (isSel || isHov) {
      ctx.beginPath();
      ctx.arc(p.x, p.y, r + 4, 0, Math.PI * 2);
      ctx.stroke();
    }

    if (isSel || isHov || e.isPlayer || e.relevance >= 800) {
      ctx.font = "11px ui-monospace, Consolas, monospace";
      ctx.fillStyle = "#e6edf3";
      ctx.fillText(e.label || e.kind || e.id, p.x + r + 5, p.y + 4);
    }

    input.hitListOut.push({ ent: e, x: p.x, y: p.y, r: Math.max(9, r + 4), depth: e.distance });
  }

  return `Top-Down Radar · ${scale.toFixed(1)} px/m · Drag pan · Scroll zoom · R recenter · Click any Ent`;
}
