import type { BridgeGpuSnapshot } from "../types/telemetry";

const GPU_COLS = ["Layer", "Parent", "Tex", "Buf", "VAO", "FBO", "RBO", "Smp", "Shd", "Prg", "Qry", "Total"];

export interface GpuExplorerProps {
  readonly gpuData: BridgeGpuSnapshot | null;
  readonly onRefresh: () => void;
}

export function GpuExplorer({ gpuData, onRefresh }: GpuExplorerProps) {
  const t = gpuData?.totals;
  const layers = gpuData?.layers ?? [];
  const cards: readonly (readonly [string, number])[] = t
    ? (
        [
          ["Total", t.total],
          ["Textures", t.textures],
          ["Buffers", t.buffers],
          ["VAOs", t.vertexArrays],
          ["FBOs", t.framebuffers],
          ["RBOs", t.renderbuffers],
          ["Samplers", t.samplers],
          ["Shaders", t.shaders],
          ["Programs", t.programs],
          ["Queries", t.queries],
          ["Pipelines", t.programPipelines],
          ["Syncs", t.syncs],
        ] as const
      ).filter(([k, v]) => k === "Total" || v > 0)
    : [];

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ justifyContent: "space-between" }}>
          <span className="small muted">
            Live <span className="mono">GlLayer</span> objects owned by this scope
          </span>
          <button onClick={onRefresh}>Refresh</button>
        </div>
      </div>

      <div className="pane-scroll panel-pad">
        {!gpuData ? (
          <div className="empty">Loading GPU resource counts...</div>
        ) : layers.length === 0 ? (
          <div className="empty">No GlLayer instances owned directly by this scope.</div>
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
            <table className="data-table">
              <thead>
                <tr>
                  {GPU_COLS.map((c, i) => (
                    <th key={c} style={i >= 2 ? { textAlign: "right" } : undefined}>
                      {c}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {layers.map((l) => (
                  <tr key={`${l.name}:${l.parent ?? ""}`} style={{ cursor: "default" }}>
                    <td className="mono">
                      <strong>{l.name}</strong>
                    </td>
                    <td className="mono xs muted">{l.parent || "-"}</td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.textures}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.buffers}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.vertexArrays}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.framebuffers}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.renderbuffers}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.samplers}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.shaders}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.programs}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      {l.queries}
                    </td>
                    <td className="mono xs" style={{ textAlign: "right" }}>
                      <strong>{l.total}</strong>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </>
        )}
      </div>
    </div>
  );
}
