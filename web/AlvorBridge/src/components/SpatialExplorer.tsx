import { useEffect, useRef } from "react";
import { useSpatialControls } from "../hooks/useSpatialControls";
import type { SpatialController } from "../hooks/useSpatialViewport";
import { catColor, formatDist } from "../lib/format";
import { drawSpatialPerspective } from "../lib/spatialPerspective";
import { drawSpatialTopDown } from "../lib/spatialTopDown";
import { stepFreeCamKeys } from "../lib/spatialTypes";
import type { SpatialHit } from "../types/spatial";
import { SpatialControls } from "./SpatialControls";

export interface SpatialExplorerProps {
  readonly spatial: SpatialController;
  readonly selectedEntId: string | null;
  readonly playerEntId: string | null;
  readonly onSelectEnt: (entId: string) => void;
}

export function SpatialExplorer({ spatial, selectedEntId, playerEntId, onSelectEnt }: SpatialExplorerProps) {
  const wrapRef = useRef<HTMLDivElement | null>(null);
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const hudRef = useRef<HTMLDivElement | null>(null);
  const hitListRef = useRef<SpatialHit[]>([]);

  const input = useSpatialControls(wrapRef, canvasRef, hitListRef, spatial, selectedEntId, onSelectEnt);
  const latestRef = useRef({ spatial, selectedEntId });
  latestRef.current = { spatial, selectedEntId };

  useEffect(() => {
    let rafId = 0;
    let lastTickMs = performance.now();

    const tick = (nowMs: number) => {
      rafId = requestAnimationFrame(tick);
      const dt = Math.min(0.1, Math.max(0.001, (nowMs - lastTickMs) / 1000));
      lastTickMs = nowMs;

      const { spatial: sp, selectedEntId: selId } = latestRef.current;
      const canvas = canvasRef.current;
      const wrap = wrapRef.current;

      if (!canvas || !wrap) return;

      if (sp.mode === "freecam" && sp.spatialData?.camera && input.keysRef.current.size > 0) {
        stepFreeCamKeys(sp.spatialData.camera, sp.freeCamRef.current, input.keysRef.current, dt);
      }

      const rect = wrap.getBoundingClientRect();
      const dpr = Math.min(2, window.devicePixelRatio || 1);
      const w = Math.max(1, Math.floor(rect.width));
      const h = Math.max(1, Math.floor(rect.height));

      if (canvas.width !== Math.floor(w * dpr) || canvas.height !== Math.floor(h * dpr)) {
        canvas.width = Math.floor(w * dpr);
        canvas.height = Math.floor(h * dpr);
      }

      const ctx = canvas.getContext("2d");

      if (!ctx) return;

      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      ctx.fillStyle = "#090d14";
      ctx.fillRect(0, 0, w, h);

      if (!sp.spatialData || !sp.spatialData.hasCamera || !sp.spatialData.camera) {
        if (hudRef.current) hudRef.current.textContent = "";

        return;
      }

      hitListRef.current = [];
      const sceneInput = {
        spatialData: sp.spatialData,
        mode: sp.mode,
        freeCam: sp.freeCamRef.current,
        topCam: sp.topCamRef.current,
        showFrame: sp.showFrame,
        frameImg: sp.frameImgRef.current,
        frameReady: sp.frameReadyRef.current,
        frameOpacity: sp.frameOpacity,
        showLinks: sp.showLinks,
        showProps: sp.showProps,
        hiddenCats: sp.hiddenCats,
        selectedEntId: selId,
        hoveredEntId: input.hoveredIdRef.current,
        hitListOut: hitListRef.current,
      };
      const hudText =
        sp.mode === "top" ? drawSpatialTopDown(ctx, w, h, sceneInput) : drawSpatialPerspective(ctx, w, h, sceneInput);

      if (hudRef.current && hudRef.current.textContent !== hudText) {
        hudRef.current.textContent = hudText;
      }
    };

    rafId = requestAnimationFrame(tick);

    return () => cancelAnimationFrame(rafId);
  }, [input.hoveredIdRef, input.keysRef]);

  const emptyMessage = !spatial.spatialData
    ? "Loading 3D spatial snapshot..."
    : !spatial.spatialData.hasCamera || !spatial.spatialData.camera
      ? "No active 3D camera in this scope. Enter gameplay or select a world scope."
      : null;

  return (
    <div className="flex-col-fill">
      <SpatialControls spatial={spatial} selectedEntId={selectedEntId} playerEntId={playerEntId} />
      <div ref={wrapRef} className="spatial-wrap">
        <canvas
          ref={canvasRef}
          id="spatialCanvas"
          className={input.dragging ? "dragging" : undefined}
          style={!input.dragging ? { cursor: input.cursorPointer ? "pointer" : "crosshair" } : undefined}
          onContextMenu={(e) => e.preventDefault()}
          onMouseDown={input.onCanvasMouseDown}
        />
        <div ref={hudRef} className="spatial-hud mono" />
        {input.tooltip ? (
          <div className="spatial-tooltip mono" style={{ left: input.tooltip.left, top: input.tooltip.top }}>
            <div>
              <strong style={{ color: catColor(input.tooltip.hit.ent.category) }}>
                {input.tooltip.hit.ent.label || input.tooltip.hit.ent.kind || input.tooltip.hit.ent.id}
              </strong>{" "}
              <span className="muted">{input.tooltip.hit.ent.id}</span>
            </div>
            <div className="muted">
              {input.tooltip.hit.ent.kind || input.tooltip.hit.ent.category || ""} ·{" "}
              {formatDist(input.tooltip.hit.ent.distance)}
            </div>
            {input.tooltip.hit.ent.subtitle ? <div>{input.tooltip.hit.ent.subtitle}</div> : null}
            <div className="muted">({input.tooltip.hit.ent.position.map((n) => n.toFixed(1)).join(", ")})</div>
          </div>
        ) : null}
        {emptyMessage ? <div className="spatial-empty">{emptyMessage}</div> : null}
      </div>
    </div>
  );
}
