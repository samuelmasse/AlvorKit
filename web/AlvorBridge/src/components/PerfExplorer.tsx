import { useEffect, useRef } from "react";
import { drawPerfChart } from "../lib/perfChart";
import type { BridgePerfSnapshot } from "../types/telemetry";

export interface PerfExplorerProps {
  readonly perfData: BridgePerfSnapshot | null;
  readonly perfRateMs: number;
  readonly onRateChange: (ms: number) => void;
  readonly onRefresh: () => void;
}

export function PerfExplorer({ perfData, perfRateMs, onRateChange, onRefresh }: PerfExplorerProps) {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);

  useEffect(() => {
    if (canvasRef.current && perfData) {
      drawPerfChart(canvasRef.current, perfData.samples);
    }
  }, [perfData]);

  const s = perfData?.summary;
  const heapMb = s ? (s.managedBytes / (1024 * 1024)).toFixed(1) : "0.0";
  const cards: readonly (readonly [string, string])[] = s
    ? [
        ["FPS", String(s.fps)],
        ["Avg Frame", `${s.avgFrameMs} ms`],
        ["P95 Frame", `${s.p95FrameMs} ms`],
        ["Max Frame", `${s.maxFrameMs} ms`],
        ["Avg Update", `${s.avgUpdateMs} ms`],
        ["Avg Render", `${s.avgRenderMs} ms`],
        ["GC (0/1/2)", `${s.gen0Total} / ${s.gen1Total} / ${s.gen2Total}`],
        ["Heap", `${heapMb} MB`],
        ["Alloc / Frame", `${s.avgAllocKb} KB`],
      ]
    : [];
  const extraEntries = perfData?.extra ? Object.entries(perfData.extra) : [];

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ justifyContent: "space-between" }}>
          <span className="small muted">Rolling frame timings, GC collections, allocations, and pass breakdown</span>
          <div className="row-flex">
            <select
              className="mono"
              title="Perf refresh rate"
              value={String(perfRateMs)}
              onChange={(e) => onRateChange(Number(e.target.value))}
            >
              <option value="0">Manual</option>
              <option value="1000">1 Hz</option>
              <option value="500">2 Hz</option>
              <option value="250">4 Hz</option>
            </select>
            <button onClick={onRefresh}>Refresh</button>
          </div>
        </div>
      </div>

      <div className="pane-scroll panel-pad">
        {!perfData ? (
          <div className="empty">Loading performance telemetry...</div>
        ) : (
          <>
            <div className="stat-grid mono">
              {cards.map(([k, v]) => (
                <div key={k} className="stat-card">
                  <span className="stat-label">{k}</span>
                  <span className="stat-val">{v}</span>
                </div>
              ))}
            </div>
            <div className="perf-chart-wrap">
              <canvas ref={canvasRef} id="perfCanvas" />
            </div>
            {extraEntries.length > 0 ? (
              <div>
                <div className="svc-section-title">World Counters</div>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th style={{ width: "40%" }}>Metric</th>
                      <th style={{ width: "60%" }}>Value</th>
                    </tr>
                  </thead>
                  <tbody>
                    {extraEntries.map(([k, v]) => (
                      <tr key={k} style={{ cursor: "default" }}>
                        <td className="mono muted">{k}</td>
                        <td className="mono">{v === null || v === undefined ? "" : String(v)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : null}
          </>
        )}
      </div>
    </div>
  );
}
