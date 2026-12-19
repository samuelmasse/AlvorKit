import type { SpatialController } from "../hooks/useSpatialViewport";
import { catColor } from "../lib/format";

export interface SpatialControlsProps {
  readonly spatial: SpatialController;
  readonly selectedEntId: string | null;
  readonly playerEntId: string | null;
}

export function SpatialControls({ spatial, selectedEntId, playerEntId }: SpatialControlsProps) {
  const { spatialData, mode, showFrame, frameWidth, frameOpacity, showLinks, showProps, hiddenCats, rateMs } = spatial;
  const canFrame = Boolean(spatialData?.hasFrameCapture && mode === "pov");

  const counts = new Map<string, number>();

  if (spatialData) {
    for (const e of spatialData.ents) {
      const c = (e.category || "prop").toLowerCase();
      counts.set(c, (counts.get(c) ?? 0) + 1);
    }
  }

  return (
    <div className="pane-subbar">
      <div className="row-flex" style={{ justifyContent: "space-between", flexWrap: "wrap", gap: 6 }}>
        <div className="row-flex" style={{ flexWrap: "wrap" }}>
          <div className="seg">
            <button className={mode === "pov" ? "active" : undefined} onClick={() => spatial.setMode("pov")}>
              Player POV
            </button>
            <button className={mode === "freecam" ? "active" : undefined} onClick={() => spatial.setMode("freecam")}>
              Freecam
            </button>
            <button className={mode === "top" ? "active" : undefined} onClick={() => spatial.setMode("top")}>
              Top-Down
            </button>
          </div>

          {canFrame ? (
            <label className="toggle" title="Overlay live GPU-downscaled game framebuffer">
              <input type="checkbox" checked={showFrame} onChange={(e) => spatial.setShowFrame(e.target.checked)} />
              Live Frame
            </label>
          ) : null}

          {canFrame && showFrame ? (
            <>
              <select
                className="mono"
                title="Live frame capture resolution"
                value={String(frameWidth)}
                onChange={(e) => spatial.setFrameWidth(Number(e.target.value))}
              >
                <option value="960">540p</option>
                <option value="1280">720p</option>
                <option value="1600">900p</option>
                <option value="1920">1080p</option>
              </select>
              <input
                type="range"
                min={25}
                max={100}
                value={Math.round(frameOpacity * 100)}
                title="Backdrop opacity"
                onChange={(e) => spatial.setFrameOpacity(Number(e.target.value) / 100)}
              />
            </>
          ) : null}

          <label className="toggle" title="Draw relationship links (CombatTarget, HeldObject, etc.)">
            <input type="checkbox" checked={showLinks} onChange={(e) => spatial.setShowLinks(e.target.checked)} />
            Links
          </label>
          <label className="toggle" title="Include background scenery and prop Ents">
            <input type="checkbox" checked={showProps} onChange={(e) => spatial.setShowProps(e.target.checked)} />
            Props
          </label>
        </div>

        <div className="row-flex">
          <button
            title="Fly Freecam to selected Ent (F)"
            onClick={() => spatial.focusEnt(selectedEntId ?? playerEntId)}
          >
            Focus
          </button>
          <button title="Snap Freecam to Player POV (R)" onClick={() => spatial.resetCamera()}>
            Reset
          </button>
          <select
            className="mono"
            title="Live refresh rate"
            value={String(rateMs)}
            onChange={(e) => spatial.setRateMs(Number(e.target.value))}
          >
            <option value="0">Manual</option>
            <option value="500">2 Hz</option>
            <option value="200">5 Hz</option>
            <option value="100">10 Hz</option>
            <option value="66">15 Hz</option>
          </select>
          <button
            onClick={() => {
              spatial.refreshSpatial();
              if (showFrame && mode === "pov") spatial.refreshFrame();
            }}
          >
            Refresh
          </button>
        </div>
      </div>

      <div className="bag-strip">
        {(spatialData?.categories ?? []).map((cat) => {
          const key = cat.toLowerCase();
          const enabled = key === "prop" ? showProps && !hiddenCats.has(key) : !hiddenCats.has(key);

          return (
            <button key={key} className={`pill${enabled ? " active" : ""}`} onClick={() => spatial.toggleCategory(key)}>
              <span className="cat-dot" style={{ background: catColor(key) }} />
              {key} {counts.get(key) ?? 0}
            </button>
          );
        })}
      </div>
    </div>
  );
}
