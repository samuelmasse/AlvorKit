import { shortType } from "../lib/format";
import type { BridgeDiffSnapshotInfo } from "../types/patchDiff";
import type { BridgeScopeNode, ExplorerTab, TopView } from "../types/session";

const GLOBAL_META: Readonly<Record<string, readonly [string, string]>> = {
  ui: ["UI Debugger", "Live window UI layout & Ent tree"],
  actions: ["Dev Actions", "Process-wide registered dev actions"],
  perf: ["Performance & GC", "Process-wide frame timings & allocations"],
  patches: ["Hot Patches", "Debug EnC hot-patch module & history"],
};

export interface ExplorerHeaderProps {
  readonly topView: TopView;
  readonly selectedScope: BridgeScopeNode | null;
  readonly explorerTab: ExplorerTab;
  readonly explorerCount: string;
  readonly globalCount: string;
  readonly hasEnts: boolean;
  readonly hasSpatial: boolean;
  readonly hasGpu: boolean;
  readonly hasSections: boolean;
  readonly playerEntId: string | null;
  readonly latestSnapshot: BridgeDiffSnapshotInfo | null;
  readonly entRateMs: number;
  readonly onSelectTab: (tab: ExplorerTab) => void;
  readonly onJumpPlayer: () => void;
  readonly onSnapshotScope: () => void;
  readonly onDiffScope: () => void;
  readonly onChangeEntRate: (ms: number) => void;
  readonly onRefreshEnts: () => void;
}

export function ExplorerHeader({
  topView,
  selectedScope,
  explorerTab,
  explorerCount,
  globalCount,
  hasEnts,
  hasSpatial,
  hasGpu,
  hasSections,
  playerEntId,
  latestSnapshot,
  entRateMs,
  onSelectTab,
  onJumpPlayer,
  onSnapshotScope,
  onDiffScope,
  onChangeEntRate,
  onRefreshEnts,
}: ExplorerHeaderProps) {
  if (topView !== "scopes") {
    const meta = GLOBAL_META[topView] ?? ["View", ""];

    return (
      <div className="pane-head">
        <div className="row-flex">
          <strong className="small">{meta[0]}</strong>
          <span className="tag mono muted">{globalCount}</span>
          <span className="xs muted">{meta[1]}</span>
        </div>
      </div>
    );
  }

  const scopeTitle = selectedScope
    ? `${shortType(selectedScope.scopeType)}${selectedScope.label ? ` · ${selectedScope.label}` : ""}`
    : "Scope";
  const showPlayer = Boolean(playerEntId && (explorerTab === "ents" || explorerTab === "spatial"));

  return (
    <div className="pane-head">
      <div className="row-flex">
        <strong className="small mono trunc">{scopeTitle}</strong>
        <div className="seg">
          {hasEnts ? (
            <button className={explorerTab === "ents" ? "active" : undefined} onClick={() => onSelectTab("ents")}>
              Ents
            </button>
          ) : null}
          {hasSpatial ? (
            <button className={explorerTab === "spatial" ? "active" : undefined} onClick={() => onSelectTab("spatial")}>
              Spatial
            </button>
          ) : null}
          {hasGpu ? (
            <button className={explorerTab === "gpu" ? "active" : undefined} onClick={() => onSelectTab("gpu")}>
              GPU
            </button>
          ) : null}
          {hasSections ? (
            <button
              className={explorerTab === "sections" ? "active" : undefined}
              onClick={() => onSelectTab("sections")}
            >
              Sections
            </button>
          ) : null}
          <button className={explorerTab === "services" ? "active" : undefined} onClick={() => onSelectTab("services")}>
            Services
          </button>
        </div>
        <span className="tag mono muted">{explorerCount}</span>
      </div>

      <div className="row-flex">
        {showPlayer ? (
          <button className="player-btn" title="Select active Player Ent" onClick={onJumpPlayer}>
            ★ Player
          </button>
        ) : null}
        {explorerTab === "ents" ? (
          <div className="row-flex">
            <button title="Capture baseline snapshot for state diff" onClick={onSnapshotScope}>
              Snapshot
            </button>
            {latestSnapshot ? (
              <button title="Diff live scope state against baseline snapshot" onClick={onDiffScope}>
                Diff ({latestSnapshot.snapshotId})
              </button>
            ) : null}
            <select
              className="mono"
              title="Ents list live refresh rate"
              value={String(entRateMs)}
              onChange={(e) => onChangeEntRate(Number(e.target.value))}
            >
              <option value="0">Manual</option>
              <option value="1000">1 Hz</option>
              <option value="500">2 Hz</option>
              <option value="200">5 Hz</option>
            </select>
            <button onClick={onRefreshEnts}>Refresh</button>
          </div>
        ) : null}
      </div>
    </div>
  );
}
