import type { BridgeSpatialEnt, Vec3 } from "../types/spatial";
import { catColor } from "./format";
import { cameraVectorsFromAngles, vAdd, vCross, vDot, vLen, vNorm, vScale, vSub, worldBasis } from "./math3d";
import {
  drawCameraFrustum,
  drawCrosshair,
  drawEdgePips,
  drawGroundGrid,
  drawSpatialLinks,
  drawWireBox,
  type EdgePip,
} from "./spatialDrawHelpers";
import { drawEntLabel, drawEntMarker, type LabelBox } from "./spatialMarkers";
import {
  computeViewportRect,
  isSpatialEntVisible,
  syncFreeCamToPlayer,
  type DrawSegFn,
  type ProjectedPoint,
  type ProjectFn,
  type SpatialSceneInput,
} from "./spatialTypes";

interface DrawEntItem {
  readonly ent: BridgeSpatialEnt;
  readonly p: ProjectedPoint;
  readonly depth: number;
}

export function drawSpatialPerspective(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  input: SpatialSceneInput,
): string {
  const cam = input.spatialData.camera;

  if (!cam) return "";

  const basis = worldBasis(cam.worldUp);
  const isPov = input.mode === "pov";
  let eye: Vec3;
  let fwd: Vec3;
  let right: Vec3;
  let up: Vec3;
  let fovY: number;

  if (isPov) {
    eye = cam.position;
    fwd = vNorm(cam.forward, basis.fwd);
    right = vNorm(vCross(fwd, cam.up), basis.right);
    up = vNorm(vCross(right, fwd), basis.up);
    fovY = cam.fovY || (70 * Math.PI) / 180;
  } else {
    if (!input.freeCam.initialized) syncFreeCamToPlayer(cam, input.freeCam, input.topCam, true);

    eye = input.freeCam.pos;
    const vecs = cameraVectorsFromAngles(input.freeCam.yaw, input.freeCam.pitch, basis);
    fwd = vecs.forward;
    right = vecs.right;
    up = vecs.up;
    fovY = (68 * Math.PI) / 180;
  }

  const fitToFrame = isPov && input.showFrame && input.frameReady && input.frameImg !== null;
  const vp = computeViewportRect(w, h, cam, fitToFrame);
  const tanHalfV = Math.tan(Math.max(0.15, Math.min(2.6, fovY)) * 0.5);
  const tanHalfH = tanHalfV * (vp.w / Math.max(1, vp.h));
  const focalY = (vp.h * 0.5) / tanHalfV;

  const project: ProjectFn = (pt) => {
    const rel = vSub(pt, eye);
    const z = vDot(rel, fwd);

    if (z <= 0.05) return null;

    return {
      x: vp.x + vp.w * (0.5 + 0.5 * (vDot(rel, right) / (z * tanHalfH))),
      y: vp.y + vp.h * (0.5 - 0.5 * (vDot(rel, up) / (z * tanHalfV))),
      z,
    };
  };

  const drawSeg: DrawSegFn = (a, b, stroke, lw = 1, dash) => {
    const za = vDot(vSub(a, eye), fwd);
    const zb = vDot(vSub(b, eye), fwd);
    const near = 0.08;

    if (za < near && zb < near) return;

    let pa = a;
    let pb = b;

    if (za < near) pa = vAdd(a, vScale(vSub(b, a), (near - za) / (zb - za)));
    else if (zb < near) pb = vAdd(b, vScale(vSub(a, b), (near - zb) / (za - zb)));

    const sa = project(pa);
    const sb = project(pb);

    if (!sa || !sb) return;

    ctx.save();
    ctx.strokeStyle = stroke;
    ctx.lineWidth = lw;
    if (dash) ctx.setLineDash([...dash]);
    ctx.beginPath();
    ctx.moveTo(sa.x, sa.y);
    ctx.lineTo(sb.x, sb.y);
    ctx.stroke();
    ctx.restore();
  };

  ctx.save();
  ctx.beginPath();
  ctx.rect(vp.x, vp.y, vp.w, vp.h);
  ctx.clip();

  if (fitToFrame && input.frameImg) {
    ctx.save();
    ctx.imageSmoothingEnabled = true;
    ctx.imageSmoothingQuality = "high";
    ctx.globalAlpha = input.frameOpacity;
    ctx.drawImage(input.frameImg, vp.x, vp.y, vp.w, vp.h);
    ctx.restore();
    ctx.strokeStyle = "rgba(255,255,255,0.18)";
    ctx.strokeRect(vp.x + 0.5, vp.y + 0.5, vp.w - 1, vp.h - 1);
  } else {
    drawGroundGrid(ctx, eye, fwd, cam, basis, vp, h, project, drawSeg);
  }

  if (!isPov) drawCameraFrustum(ctx, cam, basis, drawSeg, project);

  const ents = input.spatialData.ents.filter((e) => isSpatialEntVisible(e, input.showProps, input.hiddenCats));
  const byId = new Map<string, BridgeSpatialEnt>();

  for (const e of input.spatialData.ents) byId.set(e.id, e);

  if (input.showLinks) drawSpatialLinks(ents, byId, input.selectedEntId, input.hoveredEntId, drawSeg);

  const floorAlt = vDot(cam.position, basis.up) - 1.5;
  const drawList: DrawEntItem[] = [];
  const edgePips: EdgePip[] = [];

  for (const e of ents) {
    if (isPov && e.isPlayer && vLen(vSub(e.position, eye)) < 1.3) continue;

    const p = project(e.position);
    const rel = vSub(e.position, eye);
    const depth = vDot(rel, fwd);

    if (!p || p.x < vp.x - 40 || p.x > vp.x + vp.w + 40 || p.y < vp.y - 40 || p.y > vp.y + vp.h + 40) {
      if (isPov && (e.relevance >= 700 || e.id === input.selectedEntId)) {
        edgePips.push({ ent: e, ang: Math.atan2(-vDot(rel, up), vDot(rel, right)), dist: vLen(rel) });
      }
      continue;
    }

    drawList.push({ ent: e, p, depth });
  }

  drawList.sort((a, b) => b.depth - a.depth);
  const labelBoxes: LabelBox[] = [];

  for (const { ent: e, p, depth } of drawList) {
    const isSel = e.id === input.selectedEntId;
    const isHov = e.id === input.hoveredEntId;
    const col = catColor(e.category);
    const rad = Math.max(0.2, e.radius || 0.45);
    const minR = isSel || isHov ? 8 : e.category === "prop" ? 3 : 5;
    const sr = Math.max(minR, Math.min(72, (rad / depth) * focalY));

    if (!isPov && e.category !== "prop") {
      const alt = vDot(e.position, basis.up);

      if (Math.abs(alt - floorAlt) > 0.35 && depth < 90) {
        drawSeg(e.position, vAdd(e.position, vScale(basis.up, floorAlt - alt)), "rgba(139, 148, 158, 0.25)", 1);
      }
    }

    if (e.boxMin && e.boxMax && (isSel || isHov || (e.relevance >= 750 && depth < 35))) {
      drawWireBox(e.boxMin, e.boxMax, drawSeg, isSel ? "#ffffff" : col, isSel || isHov ? 1.5 : 0.9);
    }

    if (e.forward && (isSel || isHov || (e.relevance >= 600 && depth < 55))) {
      const tip = vAdd(e.position, vScale(vNorm(e.forward, basis.fwd), Math.max(0.8, rad * 1.9)));
      drawSeg(e.position, tip, isSel ? "#ffffff" : col, isSel || isHov ? 2 : 1.3);
    }

    drawEntMarker(ctx, e, p, sr, col, isSel, isHov);

    const wantsLabel =
      isSel || isHov || e.isPlayer || (e.relevance >= 600 && depth < 42) || (e.relevance >= 800 && depth < 80);

    if (wantsLabel) drawEntLabel(ctx, e, p, sr, depth, col, isSel, isHov, labelBoxes);

    input.hitListOut.push({ ent: e, x: p.x, y: p.y, r: Math.max(10, sr + 4), depth });
  }

  if (isPov && edgePips.length > 0) drawEdgePips(ctx, edgePips, vp, input.hitListOut);
  if (isPov) drawCrosshair(ctx, vp);

  ctx.restore();
  const eyeStr = eye.map((n) => n.toFixed(1)).join(", ");

  return isPov
    ? `Player POV · Eye (${eyeStr}) · Click any Ent to inspect`
    : `Freecam · Pos (${eyeStr}) · Drag look · Right-drag pan · WASD/QE fly · Shift boost · F focus · R reset`;
}
