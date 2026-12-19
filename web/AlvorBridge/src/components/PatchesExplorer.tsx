import { formatTime } from "../lib/format";
import type { BridgePatchCapabilities } from "../types/patchDiff";

export interface PatchesExplorerProps {
  readonly patchData: BridgePatchCapabilities | null;
  readonly onRefresh: () => void;
}

export function PatchesExplorer({ patchData, onRefresh }: PatchesExplorerProps) {
  const mod = patchData?.modules[0] ?? null;
  const hist = patchData ? [...patchData.history].reverse() : [];

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ justifyContent: "space-between" }}>
          <span className="small muted">Debug EnC hot-patch module identity, generation, and patch history</span>
          <button onClick={onRefresh}>Refresh</button>
        </div>
      </div>

      <div className="pane-scroll panel-pad">
        {!patchData ? (
          <div className="empty">Loading hot-patch state...</div>
        ) : (
          <>
            {!patchData.enabled ? (
              <div className="svc-card">
                <div className="small muted">
                  {patchData.disabledReason || "Hot Patch is disabled in this process."}
                </div>
              </div>
            ) : (
              <div className="svc-card">
                <div className="svc-section-title">Editable Module</div>
                <div className="scope-meta mono small">
                  <span>Module</span>
                  <strong>{mod?.name ?? ""}</strong>
                  <span>Generation</span>
                  <strong>
                    {mod?.generation ?? 0}
                    {patchData.restartRequired ? (
                      <>
                        {" · "}
                        <span style={{ color: "var(--warn)" }}>Restart required</span>
                      </>
                    ) : null}
                  </strong>
                  <span>MVID</span>
                  <strong className="trunc">{mod?.moduleMvid ?? ""}</strong>
                  <span>Project</span>
                  <strong className="trunc">{patchData.launch?.projectPath ?? ""}</strong>
                  <span>Runtime</span>
                  <strong>
                    .NET {patchData.runtimeVersion} · PID {patchData.processId}
                  </strong>
                </div>
              </div>
            )}

            {hist.length === 0 ? (
              <div className="empty">
                No hot patches applied yet. Run <span className="mono">alvor-bridge patch apply &lt;file.cs&gt;</span>{" "}
                after editing a method body.
              </div>
            ) : (
              <table className="data-table mono small">
                <thead>
                  <tr>
                    <th style={{ width: 52 }}>Gen</th>
                    <th style={{ width: 120 }}>Status</th>
                    <th>Target</th>
                    <th style={{ width: 110 }}>Time</th>
                    <th>Notes</th>
                  </tr>
                </thead>
                <tbody>
                  {hist.map((item) => {
                    const target = item.methodName || item.sourceFile || item.updateId;
                    const notes = item.error || (item.warnings.length > 0 ? item.warnings.join("; ") : "");

                    return (
                      <tr key={item.updateId} style={{ cursor: "default" }}>
                        <td>g{item.generation}</td>
                        <td>
                          <span className={`badge ${item.status}`}>{item.status}</span>
                        </td>
                        <td title={item.sourceFile || target}>{target}</td>
                        <td className="muted">{formatTime(item.timestampUtc)}</td>
                        <td className="muted" title={notes}>
                          {notes || "—"}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            )}
          </>
        )}
      </div>
    </div>
  );
}
