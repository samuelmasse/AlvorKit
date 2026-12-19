import type { BridgePatchCapabilities } from "../types/patchDiff";
import type { BridgeScopeGraph, BridgeSessionSummary, ConnStatus, TopView } from "../types/session";
import type { BridgeClockCommand, BridgeClockState, BridgeHeartbeatSnapshot } from "../types/telemetry";
import { ClockBar } from "./ClockBar";

export interface TopBarProps {
  readonly connStatus: ConnStatus;
  readonly session: BridgeSessionSummary | null;
  readonly graph: BridgeScopeGraph | null;
  readonly heartbeatData: BridgeHeartbeatSnapshot | null;
  readonly patchData: BridgePatchCapabilities | null;
  readonly clockState: BridgeClockState | null;
  readonly topView: TopView;
  readonly hasUi: boolean;
  readonly hasActions: boolean;
  readonly hasPatches: boolean;
  readonly onApplyClock: (cmd: BridgeClockCommand) => void;
  readonly onSelectTopView: (view: TopView) => void;
}

export function TopBar({
  connStatus,
  session,
  graph,
  heartbeatData,
  patchData,
  clockState,
  topView,
  hasUi,
  hasActions,
  hasPatches,
  onApplyClock,
  onSelectTopView,
}: TopBarProps) {
  let metaText = "Connecting...";

  if (graph) {
    const activeNodes = graph.nodes.filter((n) => n.lifecycle === "Active");
    const totalServices = activeNodes.reduce((sum, n) => sum + n.serviceCount, 0);
    const totalEnts = activeNodes.reduce((sum, n) => sum + n.entCount, 0);
    const pidPart = session ? `PID ${session.processId} · ` : "";
    metaText = `${pidPart}rev ${graph.revision} · ${activeNodes.length} scopes · ${totalServices} services · ${totalEnts} ents`;
  }

  const frozen = Boolean(heartbeatData?.isFrozen);
  const mod = patchData?.modules[0] ?? null;
  const showPatchBadge = Boolean(
    patchData?.enabled && (patchData.history.length > 0 || (mod && mod.generation > 0) || patchData.restartRequired),
  );
  const gen = mod ? mod.generation : 0;

  return (
    <header className="topbar">
      <div className="bar-left">
        <span className={`dot${connStatus ? ` ${connStatus}` : ""}`} />
        <strong>{session?.name ?? "AlvorBridge"}</strong>
        <span className="mono small muted trunc">{metaText}</span>
      </div>
      <div className="bar-right">
        {frozen && heartbeatData ? (
          <span className="status-pill err mono" title="Main frame loop heartbeat stalled — frozen eval lane active">
            Stalled {(heartbeatData.heartbeatAgeMs / 1000).toFixed(1)}s
          </span>
        ) : null}

        {showPatchBadge && patchData ? (
          <button
            className={`status-pill mono ${patchData.restartRequired ? "warn" : "ok"}`}
            title="Debug EnC hot-patch status (click to open Patches tab)"
            onClick={() => onSelectTopView("patches")}
          >
            {patchData.restartRequired ? `Patch gen ${gen} · Restart required` : `Patched gen ${gen}`}
          </button>
        ) : null}

        <ClockBar visible={Boolean(session?.hasClock)} clockState={clockState} onApply={onApplyClock} />

        <div className="seg" title="Switch workspace view">
          <button className={topView === "scopes" ? "active" : undefined} onClick={() => onSelectTopView("scopes")}>
            Scopes
          </button>
          {hasUi ? (
            <button className={topView === "ui" ? "active" : undefined} onClick={() => onSelectTopView("ui")}>
              UI
            </button>
          ) : null}
          {hasActions ? (
            <button className={topView === "actions" ? "active" : undefined} onClick={() => onSelectTopView("actions")}>
              Actions
            </button>
          ) : null}
          <button className={topView === "perf" ? "active" : undefined} onClick={() => onSelectTopView("perf")}>
            Perf
          </button>
          {hasPatches ? (
            <button className={topView === "patches" ? "active" : undefined} onClick={() => onSelectTopView("patches")}>
              Patches
            </button>
          ) : null}
          <button className={topView === "json" ? "active" : undefined} onClick={() => onSelectTopView("json")}>
            JSON
          </button>
        </div>
      </div>
    </header>
  );
}
