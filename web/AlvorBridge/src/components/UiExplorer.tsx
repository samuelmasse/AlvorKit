import { useCallback, useEffect, useRef, useState } from "react";
import { useSplitter } from "../hooks/useSplitter";
import type { UiDebuggerController } from "../hooks/useUiDebugger";
import { uiKindColor } from "../lib/format";
import { clampTooltipPosition } from "../lib/spatialPicking";
import { drawUiScene } from "../lib/uiCanvas";
import { pickUiHits } from "../lib/uiHelpers";
import type { UiHitBox } from "../types/ui";
import { UiControls } from "./UiControls";
import { UiTree } from "./UiTree";

interface UiTooltipState {
  readonly hit: UiHitBox;
  readonly left: number;
  readonly top: number;
}

export interface UiExplorerProps {
  readonly ui: UiDebuggerController;
  readonly selectedEntId: string | null;
  readonly activeEntScopeId: number | null;
  readonly onSelectEnt: (entId: string, scopeId: number) => void;
}

export function UiExplorer({ ui, selectedEntId, activeEntScopeId, onSelectEnt }: UiExplorerProps) {
  const canvasWrapRef = useRef<HTMLDivElement | null>(null);
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const hudRef = useRef<HTMLDivElement | null>(null);
  const treeWrapRef = useRef<HTMLDivElement | null>(null);
  const hitBoxesRef = useRef<UiHitBox[]>([]);
  const pickCycleRef = useRef({ key: "", index: 0 });
  const latestRef = useRef({ ui, selectedEntId, activeEntScopeId });
  latestRef.current = { ui, selectedEntId, activeEntScopeId };

  const [cursorPointer, setCursorPointer] = useState(false);
  const [tooltip, setTooltip] = useState<UiTooltipState | null>(null);
  const hSplit = useSplitter(canvasWrapRef, "y", 120, 720);

  const handleSelectUiNode = useCallback(
    (entId: string) => {
      const uiScopeId = ui.uiData?.uiScopeId;

      if (!uiScopeId) return;

      ui.expandAncestorsOf(entId);
      onSelectEnt(entId, uiScopeId);

      window.requestAnimationFrame(() => {
        const row = treeWrapRef.current?.querySelector(`[data-ui-id="${CSS.escape(entId)}"]`);
        row?.scrollIntoView({ block: "nearest" });
      });
    },
    [onSelectEnt, ui],
  );

  useEffect(() => {
    if (ui.layout === "tree") return;

    let rafId = 0;

    const tick = () => {
      rafId = requestAnimationFrame(tick);
      const { ui: curUi, selectedEntId: selId, activeEntScopeId: entScope } = latestRef.current;
      const canvas = canvasRef.current;
      const wrap = canvasWrapRef.current;

      if (!canvas || !wrap) return;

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

      if (!curUi.uiData || !curUi.uiData.hasUi || curUi.uiData.surfaces.length === 0) {
        if (hudRef.current) hudRef.current.textContent = "";

        return;
      }

      hitBoxesRef.current = [];
      const hudText = drawUiScene(ctx, w, h, {
        uiData: curUi.uiData,
        surfaceFilter: curUi.surfaceFilter,
        showFrame: curUi.showFrame,
        frameImg: curUi.frameImgRef.current,
        frameReady: curUi.frameReadyRef.current,
        frameOpacity: curUi.frameOpacity,
        showBoxes: curUi.showBoxes,
        showBoxModel: curUi.showBoxModel,
        hideEmpty: curUi.hideEmpty,
        selectedEntId: selId,
        activeEntScopeId: entScope,
        hoveredId: curUi.hoveredId,
        hitBoxesOut: hitBoxesRef.current,
      });

      if (hudRef.current && hudRef.current.textContent !== hudText) {
        hudRef.current.textContent = hudText;
      }
    };

    rafId = requestAnimationFrame(tick);

    return () => cancelAnimationFrame(rafId);
  }, [ui.layout]);

  const emptyMessage = !ui.uiData
    ? "Loading UI layout snapshot..."
    : !ui.uiData.hasUi || ui.uiData.surfaces.length === 0
      ? "No active UI runtime in this scope."
      : null;

  return (
    <div className="flex-col-fill">
      <UiControls ui={ui} onSelectUiNode={handleSelectUiNode} />
      <div className="ui-split">
        {ui.layout !== "tree" ? (
          <div
            ref={canvasWrapRef}
            className="ui-canvas-wrap"
            style={ui.layout === "split" && hSplit.sizePx !== null ? { flex: `0 0 ${hSplit.sizePx}px` } : undefined}
          >
            <canvas
              ref={canvasRef}
              id="uiCanvas"
              style={{ cursor: cursorPointer ? "pointer" : "crosshair" }}
              onMouseMove={(e) => {
                const canvas = canvasRef.current;
                const wrap = canvasWrapRef.current;

                if (!canvas || !wrap) return;

                const hits = pickUiHits(canvas, hitBoxesRef.current, e.clientX, e.clientY);
                const hit = hits[0] ?? null;
                const nextHover = hit ? hit.node.id : null;

                if (nextHover !== ui.hoveredId) {
                  ui.setHoveredId(nextHover);
                  setCursorPointer(hit !== null);
                }

                if (hit) {
                  const pos = clampTooltipPosition(wrap, e.clientX, e.clientY, 250, 84);
                  setTooltip({ hit, left: pos.left, top: pos.top });
                } else {
                  setTooltip(null);
                }
              }}
              onMouseLeave={() => {
                ui.setHoveredId(null);
                setCursorPointer(false);
                setTooltip(null);
              }}
              onClick={(e) => {
                if (!canvasRef.current) return;

                const hits = pickUiHits(canvasRef.current, hitBoxesRef.current, e.clientX, e.clientY);

                if (hits.length === 0) return;

                const key = `${Math.round(e.clientX / 4)},${Math.round(e.clientY / 4)}`;

                if (e.shiftKey && pickCycleRef.current.key === key) {
                  pickCycleRef.current.index = (pickCycleRef.current.index + 1) % hits.length;
                } else {
                  pickCycleRef.current = { key, index: 0 };
                }

                const chosen = hits[pickCycleRef.current.index] ?? hits[0];

                if (chosen) handleSelectUiNode(chosen.node.id);
              }}
            />
            <div ref={hudRef} className="spatial-hud mono" />
            {tooltip ? (
              <div className="spatial-tooltip mono" style={{ left: tooltip.left, top: tooltip.top }}>
                <div>
                  <strong style={{ color: uiKindColor(tooltip.hit.node.kind) }}>{tooltip.hit.node.kind}</strong>{" "}
                  {tooltip.hit.node.label} <span className="muted">{tooltip.hit.node.id}</span>
                </div>
                <div className="muted">
                  {Math.round(tooltip.hit.node.rect[2])}×{Math.round(tooltip.hit.node.rect[3])} @ (
                  {Math.round(tooltip.hit.node.rect[0])}, {Math.round(tooltip.hit.node.rect[1])}) ·{" "}
                  {tooltip.hit.surface.name}
                </div>
                {tooltip.hit.node.states.length > 0 ? (
                  <div className="muted">{tooltip.hit.node.states.join(" · ")}</div>
                ) : null}
              </div>
            ) : null}
            {emptyMessage ? <div className="spatial-empty">{emptyMessage}</div> : null}
          </div>
        ) : null}

        {ui.layout === "split" ? (
          <div
            className={`hsplitter${hSplit.dragging ? " dragging" : ""}`}
            title="Drag to resize UI viewport and tree"
            onMouseDown={hSplit.onMouseDown}
          />
        ) : null}

        {ui.layout !== "canvas" ? (
          <UiTree
            treeWrapRef={treeWrapRef}
            uiData={ui.uiData}
            surfaceFilter={ui.surfaceFilter}
            hideEmpty={ui.hideEmpty}
            treeSearch={ui.treeSearch}
            collapsedNodes={ui.collapsedNodes}
            selectedEntId={selectedEntId}
            activeEntScopeId={activeEntScopeId}
            hoveredId={ui.hoveredId}
            onSearchChange={ui.setTreeSearch}
            onExpandAll={ui.expandAll}
            onCollapseAll={ui.collapseAll}
            onToggleCollapse={ui.toggleCollapse}
            onHoverNode={ui.setHoveredId}
            onSelectNode={handleSelectUiNode}
          />
        ) : null}
      </div>
    </div>
  );
}
