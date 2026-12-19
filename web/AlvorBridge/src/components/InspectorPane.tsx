import type { EntInspectorController } from "../hooks/useEntInspector";
import type { ToastMessage } from "../hooks/useToast";
import type { BridgeScopeServices, ExplorerTab, TopView } from "../types/session";
import type { BridgeUiSnapshot } from "../types/ui";
import { EntInspector } from "./EntInspector";
import { ServiceInspector } from "./ServiceInspector";

export interface InspectorPaneProps {
  readonly topView: TopView;
  readonly explorerTab: ExplorerTab;
  readonly scopeServices: BridgeScopeServices | null;
  readonly selectedServiceType: string | null;
  readonly uiData: BridgeUiSnapshot | null;
  readonly hasSpatial: boolean;
  readonly inspector: EntInspectorController;
  readonly toast: ToastMessage | null;
  readonly onOpenEntsForService: (role: string, implementationType: string) => void;
  readonly onJumpToService: (scopeId: number, resolvedType: string) => void;
  readonly onLocateEnt: (entId: string) => void;
  readonly onSnapshotEnt: (scopeId: number, entId: string) => void;
  readonly onDeleteEnt: () => void;
  readonly onOpenJsonEntDetail: () => void;
  readonly onEditError: (message: string) => void;
}

export function InspectorPane({
  topView,
  explorerTab,
  scopeServices,
  selectedServiceType,
  uiData,
  hasSpatial,
  inspector,
  toast,
  onOpenEntsForService,
  onJumpToService,
  onLocateEnt,
  onSnapshotEnt,
  onDeleteEnt,
  onOpenJsonEntDetail,
  onEditError,
}: InspectorPaneProps) {
  const isServiceMode = topView === "scopes" && explorerTab === "services";
  const uiScopeMismatch =
    topView === "ui" && uiData !== null && uiData.uiScopeId > 0 && inspector.selectedEntScopeId !== uiData.uiScopeId;
  const effectiveEntId = uiScopeMismatch ? null : inspector.selectedEntId;
  const entDetail = effectiveEntId ? inspector.entDetail : null;
  const entKey = entDetail ? `${entDetail.scopeId}:${entDetail.id}` : "";
  const delArmed = entKey !== "" && inspector.deleteArmedKey === entKey;

  const heading = isServiceMode
    ? "Service Inspector"
    : effectiveEntId
      ? `${topView === "ui" ? "UI Ent" : "Ent"} Inspector · ${effectiveEntId}`
      : topView === "ui"
        ? "UI Ent Inspector"
        : "Ent Inspector";

  return (
    <section className="pane pane-inspector">
      <div className="pane-head">
        <div className="row-flex">
          {!isServiceMode && effectiveEntId && inspector.entHistory.length > 0 ? (
            <button onClick={inspector.goBackEnt}>← Back</button>
          ) : null}
          <strong className="small">{heading}</strong>
        </div>

        <div className="row-flex">
          {!isServiceMode && effectiveEntId ? (
            <select
              className="mono"
              title="Selected Ent live refresh rate"
              value={String(inspector.inspRateMs)}
              onChange={(e) => inspector.setInspRateMs(Number(e.target.value))}
            >
              <option value="0">Manual</option>
              <option value="500">2 Hz</option>
              <option value="200">5 Hz</option>
              <option value="100">10 Hz</option>
              <option value="50">20 Hz</option>
            </select>
          ) : null}

          {!isServiceMode && entDetail ? (
            <div className="row-flex">
              {hasSpatial && entDetail.position ? (
                <button onClick={() => onLocateEnt(entDetail.id)}>Locate</button>
              ) : null}
              <button
                title="Snapshot this Ent for before/after diff"
                onClick={() => onSnapshotEnt(entDetail.scopeId, entDetail.id)}
              >
                Snap
              </button>
              {entDetail.alive ? (
                <button className={`danger${delArmed ? " armed" : ""}`} onClick={onDeleteEnt}>
                  {delArmed ? "Confirm?" : "Delete"}
                </button>
              ) : null}
              <button onClick={() => inspector.refreshDetail(false)}>Refresh</button>
              <button onClick={onOpenJsonEntDetail}>JSON</button>
            </div>
          ) : null}
        </div>
      </div>

      {toast ? <div className={`insp-toast mono${toast.ok ? " ok" : ""}`}>{toast.message}</div> : null}

      <div className="pane-scroll">
        {isServiceMode ? (
          <ServiceInspector
            scopeServices={scopeServices}
            selectedServiceType={selectedServiceType}
            onOpenEntsForService={onOpenEntsForService}
            onJumpToService={onJumpToService}
          />
        ) : !effectiveEntId ? (
          <div className="empty">
            {topView === "ui"
              ? "Click a UI box on the canvas or a node in the UI tree to inspect and edit its components."
              : "Select an Ent from the list or click one in Spatial View to inspect its components."}
          </div>
        ) : !entDetail ? (
          <div className="empty mono">Loading {effectiveEntId} (or Ent was disposed)...</div>
        ) : (
          <EntInspector
            entDetail={entDetail}
            uiData={uiData}
            compFilter={inspector.compFilter}
            collapsedGroups={inspector.collapsedGroups}
            openTrees={inspector.openTrees}
            changedComps={inspector.changedComps}
            onCompFilterChange={inspector.setCompFilter}
            onToggleGroup={inspector.toggleCompGroup}
            onSetAllGroups={inspector.setAllGroups}
            onToggleTree={inspector.setTreeOpen}
            onSelectLinkedEnt={(id, scopeId) => inspector.selectEnt(id, true, scopeId)}
            onCommitComponent={(name, payload) => {
              void inspector.commitComponent(name, payload);
            }}
            onEditError={onEditError}
          />
        )}
      </div>
    </section>
  );
}
