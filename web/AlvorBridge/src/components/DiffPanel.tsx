import { shortCompField } from "../lib/format";
import type { BridgeDiffResult } from "../types/patchDiff";

export interface DiffPanelProps {
  readonly diff: BridgeDiffResult;
  readonly onSelectEnt: (entId: string, scopeId: number) => void;
  readonly onReDiff: (scopeId: number, snapshotId: string) => void;
  readonly onClose: () => void;
}

export function DiffPanel({ diff, onSelectEnt, onReDiff, onClose }: DiffPanelProps) {
  return (
    <div className="diff-panel">
      <div className="pane-head" style={{ background: "var(--surface-2)" }}>
        <div className="row-flex mono small">
          <strong>Diff vs {diff.snapshotId}</strong>
          {diff.entId ? <span className="tag">{diff.entId}</span> : null}
          <span className="diff-added">+{diff.addedEnts}</span>
          <span className="diff-removed">−{diff.removedEnts}</span>
          <span className="diff-changed">~{diff.changedEnts}</span>
        </div>
        <div className="row-flex">
          <button onClick={() => onReDiff(diff.scopeId, diff.snapshotId)}>Re-Diff</button>
          <button onClick={onClose}>Close</button>
        </div>
      </div>

      <div className="pane-scroll">
        {diff.diffs.length === 0 ? (
          <div className="empty">No state differences since snapshot.</div>
        ) : (
          diff.diffs.map((item) => {
            const cls =
              item.status === "added" ? "diff-added" : item.status === "removed" ? "diff-removed" : "diff-changed";
            const sym = item.status === "added" ? "+" : item.status === "removed" ? "−" : "~";

            return (
              <div key={item.entId} className="diff-item mono">
                <div className="diff-item-head" onClick={() => onSelectEnt(item.entId, diff.scopeId)}>
                  <span className="row-flex trunc">
                    <span className={`tag ${cls}`}>
                      {sym} {item.status}
                    </span>
                    <strong>{item.label || item.entId}</strong>
                    {item.kind ? <span className="tag muted">{item.kind}</span> : null}
                  </span>
                  <span className="xs muted">{item.entId}</span>
                </div>
                {item.changes.length > 0 ? (
                  <div className="diff-comp-list">
                    {item.changes.map((ch) => {
                      const cc =
                        ch.status === "added"
                          ? "diff-added"
                          : ch.status === "removed"
                            ? "diff-removed"
                            : "diff-changed";
                      const detail =
                        ch.status === "added"
                          ? `+ ${ch.after ?? ""}`
                          : ch.status === "removed"
                            ? `− ${ch.before ?? ""}`
                            : `${ch.before ?? ""} → ${ch.after ?? ""}`;

                      return (
                        <div key={ch.name}>
                          <span className={cc}>{shortCompField(ch.name)}</span>: <span className="muted">{detail}</span>
                        </div>
                      );
                    })}
                  </div>
                ) : null}
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
