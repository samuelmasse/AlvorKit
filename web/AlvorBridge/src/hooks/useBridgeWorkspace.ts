import { useCallback, useEffect, useRef, useState } from "react";
import type { EventFilter } from "../components/BottomDrawer";
import type { ServiceCategory } from "../components/ServicesExplorer";
import { buildJsonViewPayload } from "../lib/jsonPayload";
import {
  computeExplorerCount,
  computeGlobalCount,
  findSelectedScope,
  resolveExplorerTab,
  resolveSelectedScopeId,
  resolveUiTargetScopeId,
  shouldShowInspectorPane,
} from "../lib/workspaceState";
import type { ExplorerTab, JsonKind, TopView } from "../types/session";
import { useBridgeStream } from "./useBridgeStream";
import { useEntInspector } from "./useEntInspector";
import { useGlobalViews } from "./useGlobalViews";
import { useScopeData } from "./useScopeData";
import { useSpatialViewport } from "./useSpatialViewport";
import { useToast } from "./useToast";
import { useUiDebugger } from "./useUiDebugger";
import { useWorkspaceActions } from "./useWorkspaceActions";

export function useBridgeWorkspace() {
  const [showEnded, setShowEnded] = useState(false);
  const [requestedTopView, setRequestedTopView] = useState<TopView>("scopes");
  const [requestedTab, setRequestedTab] = useState<ExplorerTab>("ents");
  const [jsonKind, setJsonKind] = useState<JsonKind>("entDetail");
  const [selectedIdRaw, setSelectedIdRaw] = useState<number | null>(null);
  const [selectedServiceType, setSelectedServiceType] = useState<string | null>(null);
  const [svcCategory, setSvcCategory] = useState<ServiceCategory>("All");
  const [svcSearch, setSvcSearch] = useState("");
  const [eventFilter, setEventFilter] = useState<EventFilter>("Scopes");
  const [scopeRefreshNonce, setScopeRefreshNonce] = useState(0);

  const lastScopeSigRef = useRef("");
  const autoSelectEntRef = useRef<(scopeId: number, entId: string) => void>(() => {});
  const { toast, showToast } = useToast();
  const stream = useBridgeStream(showEnded);

  const selectedId = resolveSelectedScopeId(stream.graph, selectedIdRaw);
  const selScope = findSelectedScope(stream.graph, selectedId);
  const scopeActive = selScope?.lifecycle === "Active";

  const scopeData = useScopeData(
    selectedId,
    scopeActive &&
      ((requestedTopView === "scopes" && requestedTab === "ents") ||
        (requestedTopView === "json" && jsonKind === "ents")),
    scopeActive && requestedTopView === "scopes" && requestedTab === "sections",
    stream.updateNodeEntCount,
    useCallback((sid: number, eid: string) => autoSelectEntRef.current(sid, eid), []),
    showToast,
  );
  const spatial = useSpatialViewport(
    selectedId,
    scopeActive && requestedTopView === "scopes" && requestedTab === "spatial",
  );
  const uiTargetBase = resolveUiTargetScopeId(null, stream.graph, selectedId);
  const ui = useUiDebugger(uiTargetBase, requestedTopView === "ui");
  const uiTargetId = resolveUiTargetScopeId(ui.uiData, stream.graph, selectedId);
  const globals = useGlobalViews(requestedTopView === "perf");

  const hasUi = Boolean(stream.session?.hasUi || scopeData.scopeEnts?.hasUi || ui.uiData?.hasUi);
  const hasActions = Boolean(stream.session?.hasActions);
  const hasPatches = Boolean(
    stream.session?.hasPatch || stream.patchData?.enabled || (stream.patchData?.history.length ?? 0) > 0,
  );
  const topView: TopView =
    (requestedTopView === "ui" && !hasUi) ||
    (requestedTopView === "actions" && !hasActions) ||
    (requestedTopView === "patches" && !hasPatches)
      ? "scopes"
      : requestedTopView;

  const entsLoaded = scopeData.scopeEnts !== null && selScope !== null && scopeData.scopeEnts.scopeId === selScope.id;
  const hasEnts = !selScope || selScope.entCount > 0 || !entsLoaded || (scopeData.scopeEnts?.arenas.length ?? 0) > 0;
  const hasSpatial = Boolean(scopeData.scopeEnts?.hasSpatial || spatial.spatialData?.hasCamera);
  const hasGpu = Boolean(entsLoaded && scopeData.scopeEnts?.hasGpu);
  const sections = entsLoaded && scopeData.scopeEnts ? scopeData.scopeEnts.sections : [];
  const explorerTab = resolveExplorerTab(requestedTab, hasEnts, hasSpatial, hasGpu, sections.length > 0);
  const showInspector = shouldShowInspectorPane(topView, explorerTab);
  const entInspVisible =
    topView === "ui" ||
    (topView === "scopes" && (explorerTab === "ents" || explorerTab === "spatial")) ||
    (topView === "json" && jsonKind === "entDetail");

  const inspector = useEntInspector(selectedId, entInspVisible, showToast);
  const activeEntScopeId = inspector.selectedEntScopeId ?? selectedId;
  const playerEntId = scopeData.scopeEnts?.playerEntId ?? spatial.spatialData?.camera?.playerEntId ?? null;

  autoSelectEntRef.current = (sid, eid) => {
    if (!inspector.selectedEntId) inspector.selectEnt(eid, false, sid);
  };

  useEffect(() => {
    if (stream.session) document.title = `AlvorBridge — ${stream.session.name}`;
  }, [stream.session]);

  const syncRef = useRef({ scopeData, spatial, stream, topView, requestedTab });
  syncRef.current = { scopeData, spatial, stream, topView, requestedTab };

  useEffect(() => {
    if (!selScope) return;

    const sig = `${selScope.id}:${selScope.serviceCount}:${selScope.lifecycle}:${scopeRefreshNonce}`;

    if (sig === lastScopeSigRef.current) return;

    const scopeChanged = !lastScopeSigRef.current.startsWith(`${selScope.id}:`);
    lastScopeSigRef.current = sig;
    const { scopeData: sd, spatial: sp, stream: st, topView: tv, requestedTab: rt } = syncRef.current;

    if (scopeChanged) {
      setRequestedTab(selScope.entCount > 0 ? "ents" : "services");
      sd.resetScopeData(false);
      sp.resetSpatial();
    }

    sd.refreshServices(selScope.id);
    if (selScope.lifecycle === "Active" || selScope.entCount > 0 || rt === "ents") {
      sd.refreshEnts(selScope.id, scopeChanged, false);
    }
    if (tv === "scopes" && rt === "spatial") sp.refreshSpatial();
    if (tv === "scopes" && rt === "gpu") sd.refreshGpu(selScope.id);
    if (tv === "scopes" && rt === "sections" && sd.activeSectionName) sd.refreshSection(selScope.id);
    if (st.session?.hasClock) st.refreshClock();
  }, [scopeRefreshNonce, selScope]);

  const invalidateScopeSync = useCallback(() => {
    lastScopeSigRef.current = "";
    setScopeRefreshNonce((n) => n + 1);
  }, []);

  const actions = useWorkspaceActions({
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
  });

  const explorerCount = computeExplorerCount(
    explorerTab,
    selectedId,
    scopeData.scopeEnts,
    scopeData.entFetchError,
    scopeData.diffOpen,
    scopeData.activeDiff,
    spatial.spatialData,
    spatial.showProps,
    spatial.hiddenCats,
    scopeData.gpuData,
    scopeData.activeSectionName,
    scopeData.scopeServices,
  );
  const globalCount = computeGlobalCount(
    topView,
    ui.uiData,
    globals.actionsList,
    globals.actionSearch,
    globals.perfData,
    stream.patchData,
  );
  const jsonPayload = buildJsonViewPayload({
    jsonKind,
    selectedId,
    activeEntScopeId,
    selectedEntId: inspector.selectedEntId,
    entDetail: inspector.entDetail,
    scopeEnts: scopeData.scopeEnts,
    entQuery: scopeData.entQuery,
    spatialData: spatial.spatialData,
    uiData: ui.uiData,
    gpuData: scopeData.gpuData,
    sectionData: scopeData.sectionData,
    activeSectionName: scopeData.activeSectionName,
    perfData: globals.perfData,
    patchData: stream.patchData,
    heartbeatData: stream.heartbeatData,
    actionsList: globals.actionsList,
    clockState: stream.clockState,
    logBuffer: stream.logBuffer,
    scopeServices: scopeData.scopeServices,
    graph: stream.graph,
    showEnded,
    timeline: stream.timeline,
    eventFilter,
  });

  return {
    ...actions,
    showEnded,
    setShowEnded,
    topView,
    explorerTab,
    jsonKind,
    selectedId,
    selScope,
    selectedServiceType,
    setSelectedServiceType,
    svcCategory,
    setSvcCategory,
    svcSearch,
    setSvcSearch,
    eventFilter,
    setEventFilter,
    toast,
    showToast,
    stream,
    scopeData,
    spatial,
    ui,
    globals,
    inspector,
    activeEntScopeId,
    playerEntId,
    hasUi,
    hasActions,
    hasPatches,
    hasEnts,
    hasSpatial,
    hasGpu,
    sections,
    showInspector,
    explorerCount,
    globalCount,
    jsonPayload,
    setRequestedTopView,
    setRequestedTab,
    setJsonKind,
  };
}

export type BridgeWorkspace = ReturnType<typeof useBridgeWorkspace>;
