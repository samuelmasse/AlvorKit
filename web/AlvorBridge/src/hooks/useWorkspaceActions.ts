import { useCallback } from "react";
import { applyClock } from "../api/endpoints";
import type { ServiceCategory } from "../components/ServicesExplorer";
import { shortType } from "../lib/format";
import type { ExplorerTab, JsonKind, TopView } from "../types/session";
import type { SpatialController } from "../types/spatial";
import type { BridgeClockCommand } from "../types/telemetry";
import type { BridgeStreamState } from "./useBridgeStream";
import type { EntInspectorController } from "./useEntInspector";
import type { GlobalViewsController } from "./useGlobalViews";
import { INITIAL_ENT_QUERY, type ScopeDataController } from "./useScopeData";
import type { UiDebuggerController } from "./useUiDebugger";

export interface WorkspaceActionsDeps {
  readonly selectedId: number | null;
  readonly uiTargetId: number | null;
  readonly topView: TopView;
  readonly explorerTab: ExplorerTab;
  readonly showInspector: boolean;
  readonly stream: BridgeStreamState;
  readonly scopeData: ScopeDataController;
  readonly spatial: SpatialController;
  readonly ui: UiDebuggerController;
  readonly globals: GlobalViewsController;
  readonly inspector: EntInspectorController;
  readonly showToast: (msg: string, ok: boolean) => void;
  readonly setSelectedIdRaw: (id: number | null) => void;
  readonly setSelectedServiceType: (type: string | null) => void;
  readonly setSvcCategory: (cat: ServiceCategory) => void;
  readonly setSvcSearch: (val: string) => void;
  readonly setRequestedTopView: (view: TopView) => void;
  readonly setRequestedTab: (tab: ExplorerTab) => void;
  readonly setJsonKind: (kind: JsonKind) => void;
  readonly invalidateScopeSync: () => void;
}

export function useWorkspaceActions(deps: WorkspaceActionsDeps) {
  const {
    selectedId,
    uiTargetId,
    topView,
    explorerTab,
    showInspector,
    stream,
    scopeData,
    spatial,
    ui,
    globals,
    inspector,
    showToast,
    setSelectedIdRaw,
    setSelectedServiceType,
    setSvcCategory,
    setSvcSearch,
    setRequestedTopView,
    setRequestedTab,
    setJsonKind,
    invalidateScopeSync,
  } = deps;

  const selectNode = useCallback(
    (id: number) => {
      setSelectedIdRaw(id);
      setSelectedServiceType(null);
      setSvcCategory("All");
      inspector.resetInspector();
      scopeData.resetScopeData(false);
      spatial.resetSpatial();
      ui.resetUi();
      invalidateScopeSync();
    },
    [inspector, invalidateScopeSync, scopeData, setSelectedIdRaw, setSelectedServiceType, setSvcCategory, spatial, ui],
  );

  const selectTopView = useCallback(
    (view: TopView) => {
      setRequestedTopView(view);

      if (view === "ui" && uiTargetId !== null) {
        ui.refreshUi(uiTargetId, false);
        if (ui.showFrame && ui.layout !== "tree") ui.refreshFrame(uiTargetId);
      } else if (view === "actions") globals.refreshActions();
      else if (view === "perf") globals.refreshPerf(false);
      else if (view === "patches") stream.refreshPatch();
    },
    [globals, setRequestedTopView, stream, ui, uiTargetId],
  );

  const selectTab = useCallback(
    (tab: ExplorerTab) => {
      setRequestedTab(tab);

      if (selectedId === null) return;

      if (tab === "ents") scopeData.refreshEnts(selectedId, !inspector.selectedEntId, false);
      else if (tab === "spatial") {
        spatial.refreshSpatial();
        if (spatial.showFrame && spatial.mode === "pov") spatial.refreshFrame();
      } else if (tab === "gpu") scopeData.refreshGpu(selectedId);
      else if (tab === "sections" && scopeData.activeSectionName) scopeData.refreshSection(selectedId);
    },
    [inspector.selectedEntId, scopeData, selectedId, setRequestedTab, spatial],
  );

  const applyClockCmd = useCallback(
    async (cmd: BridgeClockCommand) => {
      const res = await applyClock(cmd);

      if (!res.ok || !res.data) {
        if (res.error) showToast(`Clock: ${res.error}`, false);

        return;
      }

      stream.setClockState(res.data);

      if (topView === "scopes" && selectedId !== null) {
        if (explorerTab === "ents") scopeData.refreshEnts(selectedId, false, false);
        else if (explorerTab === "spatial") {
          spatial.refreshSpatial();
          if (spatial.showFrame && spatial.mode === "pov") spatial.refreshFrame();
        } else if (explorerTab === "sections" && scopeData.activeSectionName) scopeData.refreshSection(selectedId);
        else if (explorerTab === "gpu") scopeData.refreshGpu(selectedId);
      } else if (topView === "ui" && uiTargetId !== null) {
        ui.refreshUi(uiTargetId, false);
        if (ui.showFrame && ui.layout !== "tree") ui.refreshFrame(uiTargetId);
      } else if (topView === "perf") globals.refreshPerf(false);

      if (inspector.selectedEntId && showInspector) inspector.refreshDetail(false);
    },
    [
      explorerTab,
      globals,
      inspector,
      scopeData,
      selectedId,
      showInspector,
      showToast,
      spatial,
      stream,
      topView,
      ui,
      uiTargetId,
    ],
  );

  const selectJsonKind = useCallback(
    (kind: JsonKind) => {
      setJsonKind(kind);
      if (kind === "ents" && !scopeData.scopeEnts && selectedId !== null)
        scopeData.refreshEnts(selectedId, false, false);
      if (kind === "spatial" && !spatial.spatialData && selectedId !== null) spatial.refreshSpatial();
      if (kind === "ui" && !ui.uiData && uiTargetId !== null) ui.refreshUi(uiTargetId, false);
      if (kind === "gpu" && selectedId !== null) scopeData.refreshGpu(selectedId);
      if (kind === "section" && selectedId !== null && scopeData.activeSectionName)
        scopeData.refreshSection(selectedId);
      if (kind === "perf") globals.refreshPerf(false);
      if (kind === "patch") stream.refreshPatch();
      if (kind === "heartbeat") stream.refreshHeartbeat();
      if (kind === "actions") globals.refreshActions();
      if (kind === "clock") stream.refreshClock();
    },
    [globals, scopeData, selectedId, setJsonKind, spatial, stream, ui, uiTargetId],
  );

  const jumpToService = useCallback(
    (scopeId: number, type: string) => {
      setRequestedTopView("scopes");
      setRequestedTab("services");
      setSvcSearch("");
      setSvcCategory("All");
      setSelectedIdRaw(scopeId);
      setSelectedServiceType(type);
      invalidateScopeSync();
    },
    [
      invalidateScopeSync,
      setRequestedTab,
      setRequestedTopView,
      setSelectedIdRaw,
      setSelectedServiceType,
      setSvcCategory,
      setSvcSearch,
    ],
  );

  const openEntsForService = useCallback(
    (role: string, fullType: string) => {
      setRequestedTab("ents");
      inspector.resetInspector();
      scopeData.updateEntQuery(
        {
          ...INITIAL_ENT_QUERY,
          bag: role === "ECS Bag" ? shortType(fullType) : "",
          arena: role === "ECS Arena" ? shortType(fullType) : "",
          sort: scopeData.entQuery.sort,
        },
        selectedId,
        true,
      );
    },
    [inspector, scopeData, selectedId, setRequestedTab],
  );

  return { selectNode, selectTopView, selectTab, applyClockCmd, selectJsonKind, jumpToService, openEntsForService };
}
