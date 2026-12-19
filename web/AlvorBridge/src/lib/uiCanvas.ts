import type { BridgeUiSnapshot, UiHitBox } from "../types/ui";
import { uiKindColor } from "./format";
import { drawUiBoxModelOverlay } from "./uiBoxModel";
import { activeUiSurfaces, isUiNodeEmpty } from "./uiHelpers";

export interface UiSceneInput {
  readonly uiData: BridgeUiSnapshot;
  readonly surfaceFilter: number;
  readonly showFrame: boolean;
  readonly frameImg: HTMLImageElement | null;
  readonly frameReady: boolean;
  readonly frameOpacity: number;
  readonly showBoxes: boolean;
  readonly showBoxModel: boolean;
  readonly hideEmpty: boolean;
  readonly selectedEntId: string | null;
  readonly activeEntScopeId: number | null;
  readonly hoveredId: string | null;
  readonly hitBoxesOut: UiHitBox[];
}

export function drawUiScene(ctx: CanvasRenderingContext2D, w: number, h: number, input: UiSceneInput): string {
  const { uiData } = input;
  const cw = Math.max(1, uiData.canvasWidth || 1280);
  const ch = Math.max(1, uiData.canvasHeight || 720);
  const pad = 12;
  const scale = Math.min(Math.max(1, w - pad * 2) / cw, Math.max(1, h - pad * 2) / ch);
  const vx = Math.floor((w - cw * scale) * 0.5);
  const vy = Math.floor((h - ch * scale) * 0.5);
  const vw = cw * scale;
  const vh = ch * scale;
  const toX = (x: number) => vx + x * scale;
  const toY = (y: number) => vy + y * scale;

  ctx.fillStyle = "#0f1520";
  ctx.fillRect(vx, vy, vw, vh);

  const hasFrame = input.showFrame && input.frameReady && input.frameImg !== null;

  if (hasFrame && input.frameImg) {
    ctx.save();
    ctx.imageSmoothingEnabled = true;
    ctx.imageSmoothingQuality = "high";
    ctx.globalAlpha = input.frameOpacity;
    ctx.drawImage(input.frameImg, vx, vy, vw, vh);
    ctx.restore();
  } else {
    ctx.save();
    ctx.strokeStyle = "rgba(139, 148, 158, 0.08)";
    ctx.lineWidth = 1;
    const step = Math.max(24, Math.round(64 * scale));

    for (let gx = vx; gx <= vx + vw; gx += step) {
      ctx.beginPath();
      ctx.moveTo(gx, vy);
      ctx.lineTo(gx, vy + vh);
      ctx.stroke();
    }

    for (let gy = vy; gy <= vy + vh; gy += step) {
      ctx.beginPath();
      ctx.moveTo(vx, gy);
      ctx.lineTo(vx + vw, gy);
      ctx.stroke();
    }

    ctx.restore();
  }

  ctx.strokeStyle = "rgba(255, 255, 255, 0.22)";
  ctx.lineWidth = 1;
  ctx.strokeRect(vx + 0.5, vy + 0.5, vw - 1, vh - 1);

  const surfs = activeUiSurfaces(uiData, input.surfaceFilter);
  const uiScope = uiData.uiScopeId;
  let focusEntry: UiHitBox | null = null;
  let hoverEntry: UiHitBox | null = null;

  for (const s of surfs) {
    for (const n of s.nodes) {
      const sr = n.screenRect;
      const x = toX(sr[0]);
      const y = toY(sr[1]);
      const rw = sr[2] * scale;
      const rh = sr[3] * scale;
      const empty = isUiNodeEmpty(n);
      const isSel = input.selectedEntId === n.id && input.activeEntScopeId === uiScope;
      const isHov = input.hoveredId === n.id;

      if (isSel) focusEntry = { surface: s, node: n, x, y, w: rw, h: rh };
      if (isHov) hoverEntry = { surface: s, node: n, x, y, w: rw, h: rh };
      if (input.hideEmpty && empty && !isSel && !isHov) continue;
      if (rw < 0.5 || rh < 0.5) continue;

      input.hitBoxesOut.push({ surface: s, node: n, x, y, w: rw, h: rh });

      const col = uiKindColor(n.kind);
      const st = n.states;
      const isLiveHover = st.includes("hovered");
      const isLiveFocus = st.includes("focused");

      if (!hasFrame) {
        if (n.color && n.color[3] > 0.01) {
          const r = Math.round(n.color[0] * 255);
          const g = Math.round(n.color[1] * 255);
          const b = Math.round(n.color[2] * 255);
          ctx.fillStyle = `rgba(${r},${g},${b},${Math.min(0.85, n.color[3])})`;
          ctx.fillRect(x, y, rw, rh);
        } else if (n.kind === "Button" || n.kind === "Image" || n.kind === "Custom") {
          ctx.fillStyle = "rgba(255,255,255,0.04)";
          ctx.fillRect(x, y, rw, rh);
        }
      }

      if (input.showBoxes || isSel || isHov || isLiveHover || isLiveFocus) {
        ctx.save();
        ctx.strokeStyle = isSel ? "#ffffff" : isLiveHover ? "#f2c94c" : isLiveFocus ? "#58a6ff" : col;
        const baseAlpha = n.kind === "Root" || n.kind === "Container" ? 0.28 : 0.62;
        ctx.globalAlpha = isSel || isHov || isLiveHover || isLiveFocus ? 0.95 : baseAlpha;
        ctx.lineWidth = isSel ? 2 : isHov || isLiveHover ? 1.6 : 1;
        if (st.includes("floating")) ctx.setLineDash([4, 3]);
        ctx.strokeRect(x + 0.5, y + 0.5, Math.max(0, rw - 1), Math.max(0, rh - 1));
        ctx.restore();
      }

      if (!hasFrame && n.text && rw > 18 && rh > 10) {
        ctx.save();
        ctx.beginPath();
        ctx.rect(x + 2, y + 1, Math.max(0, rw - 4), Math.max(0, rh - 2));
        ctx.clip();
        ctx.font = "11px ui-monospace, Consolas, monospace";
        ctx.fillStyle = "#e6edf3";
        ctx.fillText(n.text, x + 4, y + Math.min(rh - 3, Math.max(11, rh * 0.5 + 4)));
        ctx.restore();
      }
    }
  }

  if (input.showBoxModel) {
    if (focusEntry) drawUiBoxModelOverlay(ctx, focusEntry, scale, true);
    if (hoverEntry && (!focusEntry || hoverEntry.node.id !== focusEntry.node.id)) {
      drawUiBoxModelOverlay(ctx, hoverEntry, scale, false);
    }
  }

  if (uiData.mousePosition) {
    const mx = toX(uiData.mousePosition[0]);
    const my = toY(uiData.mousePosition[1]);

    if (mx >= vx && mx <= vx + vw && my >= vy && my <= vy + vh) {
      ctx.save();
      ctx.strokeStyle = "rgba(242, 201, 76, 0.85)";
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.moveTo(mx - 7, my);
      ctx.lineTo(mx + 7, my);
      ctx.moveTo(mx, my - 7);
      ctx.lineTo(mx, my + 7);
      ctx.stroke();
      ctx.restore();
    }
  }

  const mouseTxt = uiData.mousePosition
    ? ` · Mouse (${Math.round(uiData.mousePosition[0])}, ${Math.round(uiData.mousePosition[1])})`
    : "";

  const surfPlural = surfs.length === 1 ? "" : "s";
  const hint = "Click to inspect · Shift+Click cycles stacked layers";

  return `Canvas ${cw}×${ch} · ${surfs.length} surface${surfPlural}${mouseTxt} · ${hint}`;
}
