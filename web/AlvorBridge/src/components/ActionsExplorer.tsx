import type { ActionOutputEntry, BridgeActionInfo } from "../types/telemetry";
import { ActionCard } from "./ActionCard";

export interface ActionsExplorerProps {
  readonly actionsList: readonly BridgeActionInfo[] | null;
  readonly actionSearch: string;
  readonly actionOutputs: ReadonlyMap<string, ActionOutputEntry>;
  readonly onSearchChange: (val: string) => void;
  readonly onRefresh: () => void;
  readonly onRunAction: (name: string, args: Readonly<Record<string, unknown>>) => void;
  readonly onValidationError: (name: string, message: string) => void;
}

export function ActionsExplorer({
  actionsList,
  actionSearch,
  actionOutputs,
  onSearchChange,
  onRefresh,
  onRunAction,
  onValidationError,
}: ActionsExplorerProps) {
  const q = actionSearch.trim().toLowerCase();
  const filtered = (actionsList ?? []).filter(
    (a) =>
      !q ||
      a.name.toLowerCase().includes(q) ||
      a.description.toLowerCase().includes(q) ||
      (a.category ?? "").toLowerCase().includes(q),
  );

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ justifyContent: "space-between", gap: 6 }}>
          <input
            type="text"
            className="mono"
            style={{ flex: 1 }}
            placeholder="Filter actions..."
            value={actionSearch}
            onChange={(e) => onSearchChange(e.target.value)}
          />
          <button onClick={onRefresh}>Refresh</button>
        </div>
      </div>

      <div className="pane-scroll panel-pad">
        {actionsList === null ? (
          <div className="empty">Loading registered actions...</div>
        ) : filtered.length === 0 ? (
          <div className="empty">No registered dev actions match filter.</div>
        ) : (
          filtered.map((action) => (
            <ActionCard
              key={action.name}
              action={action}
              output={actionOutputs.get(action.name)}
              onRun={onRunAction}
              onValidationError={onValidationError}
            />
          ))
        )}
      </div>
    </div>
  );
}
