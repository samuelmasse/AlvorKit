import type { UiDebuggerController } from "../hooks/useUiDebugger";

export interface UiControlsProps {
  readonly ui: UiDebuggerController;
  readonly onSelectUiNode: (entId: string) => void;
}

export function UiControls({ ui, onSelectUiNode }: UiControlsProps) {
  const { uiData, layout, showFrame, frameWidth, frameOpacity, showBoxes, showBoxModel, hideEmpty, surfaceFilter } = ui;
  const canFrame = Boolean(uiData?.hasFrameCapture && layout !== "tree");
  const surfs = uiData?.surfaces ?? [];

  return (
    <div className="pane-subbar">
      <div className="row-flex" style={{ justifyContent: "space-between", flexWrap: "wrap", gap: 6 }}>
        <div className="row-flex" style={{ flexWrap: "wrap" }}>
          <div className="seg">
            <button className={layout === "split" ? "active" : undefined} onClick={() => ui.setLayout("split")}>
              Split
            </button>
            <button className={layout === "canvas" ? "active" : undefined} onClick={() => ui.setLayout("canvas")}>
              Canvas
            </button>
            <button className={layout === "tree" ? "active" : undefined} onClick={() => ui.setLayout("tree")}>
              Tree
            </button>
          </div>

          {canFrame ? (
            <label className="toggle" title="Overlay live GPU-downscaled game framebuffer behind UI boxes">
              <input type="checkbox" checked={showFrame} onChange={(e) => ui.setShowFrame(e.target.checked)} />
              Live Frame
            </label>
          ) : null}

          {canFrame && showFrame ? (
            <>
              <select
                className="mono"
                title="Live frame capture resolution"
                value={String(frameWidth)}
                onChange={(e) => ui.setFrameWidth(Number(e.target.value))}
              >
                <option value="960">540p</option>
                <option value="1280">720p</option>
                <option value="1600">900p</option>
                <option value="1920">1080p</option>
              </select>
              <input
                type="range"
                min={20}
                max={100}
                value={Math.round(frameOpacity * 100)}
                title="Backdrop opacity"
                onChange={(e) => ui.setFrameOpacity(Number(e.target.value) / 100)}
              />
            </>
          ) : null}

          <label className="toggle" title="Draw wireframe bounds for UI nodes">
            <input type="checkbox" checked={showBoxes} onChange={(e) => ui.setShowBoxes(e.target.checked)} />
            Wireframes
          </label>
          <label className="toggle" title="Highlight margin, padding, and dimensions for hovered/selected UI nodes">
            <input type="checkbox" checked={showBoxModel} onChange={(e) => ui.setShowBoxModel(e.target.checked)} />
            Box Model
          </label>
          <label className="toggle" title="Hide 0x0 or zero-alpha empty overlay nodes">
            <input type="checkbox" checked={hideEmpty} onChange={(e) => ui.setHideEmpty(e.target.checked)} />
            Hide Empty
          </label>
        </div>

        <div className="row-flex">
          {uiData?.hoveredEntId ? (
            <button
              className="pill"
              title="Select currently hovered UI Ent"
              onClick={() => uiData.hoveredEntId && onSelectUiNode(uiData.hoveredEntId)}
            >
              Hovered
            </button>
          ) : null}
          {uiData?.focusedEntId ? (
            <button
              className="pill"
              title="Select currently focused UI Ent"
              onClick={() => uiData.focusedEntId && onSelectUiNode(uiData.focusedEntId)}
            >
              Focused
            </button>
          ) : null}
          <select
            className="mono"
            title="UI debug live refresh rate"
            value={String(ui.rateMs)}
            onChange={(e) => ui.setRateMs(Number(e.target.value))}
          >
            <option value="0">Manual</option>
            <option value="500">2 Hz</option>
            <option value="200">5 Hz</option>
            <option value="100">10 Hz</option>
          </select>
          <button
            onClick={() => {
              ui.refreshUi(undefined, false);
              if (showFrame && layout !== "tree") ui.refreshFrame();
            }}
          >
            Refresh
          </button>
        </div>
      </div>

      {surfs.length > 0 && uiData ? (
        <div className="bag-strip">
          <button className={`pill${surfaceFilter < 0 ? " active" : ""}`} onClick={() => ui.setSurfaceFilter(-1)}>
            All surfaces ({uiData.totalNodes})
          </button>
          {surfs.map((s) => {
            const sz = `${Math.round(s.logicalSize[0])}×${Math.round(s.logicalSize[1])}`;
            const sc = s.scale ? ` @ ${Number(s.scale.toFixed(2))}x` : "";

            return (
              <button
                key={s.index}
                className={`pill${surfaceFilter === s.index ? " active" : ""}`}
                onClick={() => ui.setSurfaceFilter(s.index)}
              >
                {s.name} {sz}
                {sc} ({s.nodeCount})
              </button>
            );
          })}
        </div>
      ) : null}
    </div>
  );
}
