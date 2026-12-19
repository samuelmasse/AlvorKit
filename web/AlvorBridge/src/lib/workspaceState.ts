import { orderedNodes } from "./format";
import { isSpatialEntVisible } from "./spatialTypes";
import type { BridgeScopeEnts } from "../types/ents";
import type { BridgeDiffResult, BridgePatchCapabilities } from "../types/patchDiff";
import type { BridgeScopeGraph, BridgeScopeNode, BridgeScopeServices, ExplorerTab, TopView } from "../types/session";
import type { BridgeSpatialSnapshot } from "../types/spatial";
import type { BridgeActionInfo, BridgeGpuSnapshot, BridgePerfSnapshot } from "../types/telemetry";
import type { BridgeUiSnapshot } from "../types/ui";

export function resolveSelectedScopeId(graph: BridgeScopeGraph | null, currentId: number | null): number | null {
  if (!graph) return currentId;
  if (currentId !== null && graph.nodes.some((n) => n.id === currentId)) return currentId;

  const list = orderedNodes(graph.nodes);
  const withEnts = [...list].reverse().find((x) => x.node.lifecycle === "Active" && x.node.entCount > 0);

  return withEnts ? withEnts.node.id : (list[list.length - 1]?.node.id ?? null);
}

export function resolveUiTargetScopeId(
  uiData: BridgeUiSnapshot | null,
  graph: BridgeScopeGraph | null,
  selectedId: number | null,
): number | null {
  if (uiData?.uiScopeId && graph?.nodes.some((n) => n.id === uiData.uiScopeId && n.lifecycle === "Active")) {
    return uiData.uiScopeId;
  }

  if (graph) {
    const rootActive = graph.nodes.find((n) => n.lifecycle === "Active" && n.parentId === null);
    if (rootActive) return rootActive.id;

    const anyActive = graph.nodes.find((n) => n.lifecycle === "Active");
    if (anyActive) return anyActive.id;
  }

  return selectedId;
}

export function resolveExplorerTab(
  requested: ExplorerTab,
  hasEnts: boolean,
  hasSpatial: boolean,
  hasGpu: boolean,
  hasSections: boolean,
): ExplorerTab {
  if (requested === "ents" && !hasEnts) return hasGpu ? "gpu" : "services";
  if (requested === "spatial" && !hasSpatial) return hasEnts ? "ents" : "services";
  if (requested === "gpu" && !hasGpu) return hasEnts ? "ents" : "services";
  if (requested === "sections" && !hasSections) return hasEnts ? "ents" : "services";

  return requested;
}

export function shouldShowInspectorPane(topView: TopView, explorerTab: ExplorerTab): boolean {
  if (topView === "ui") return true;
  if (topView !== "scopes") return false;

  return explorerTab === "ents" || explorerTab === "spatial" || explorerTab === "services";
}

export function computeExplorerCount(
  explorerTab: ExplorerTab,
  selectedId: number | null,
  scopeEnts: BridgeScopeEnts | null,
  entFetchError: string,
  diffOpen: boolean,
  activeDiff: BridgeDiffResult | null,
  spatialData: BridgeSpatialSnapshot | null,
  showProps: boolean,
  hiddenCats: ReadonlySet<string>,
  gpuData: BridgeGpuSnapshot | null,
  activeSectionName: string,
  scopeServices: BridgeScopeServices | null,
): string {
  if (explorerTab === "ents") {
    if (diffOpen && activeDiff && activeDiff.scopeId === selectedId) return `${activeDiff.diffs.length} diffs`;
    if (!scopeEnts) return entFetchError ? "Err" : "...";
    if (scopeEnts.lifecycle === "Ended") return "Released";

    return scopeEnts.matched === scopeEnts.totalLive
      ? `${scopeEnts.totalLive}`
      : `${scopeEnts.matched} / ${scopeEnts.totalLive}`;
  }

  if (explorerTab === "spatial") {
    if (!spatialData) return "...";

    const vis = spatialData.ents.filter((e) => isSpatialEntVisible(e, showProps, hiddenCats)).length;

    return `${vis} / ${spatialData.totalCount}`;
  }

  if (explorerTab === "gpu") return gpuData ? `${gpuData.totals.total} objs` : "...";
  if (explorerTab === "sections") return activeSectionName || "0";
  if (!scopeServices) return "0";

  return scopeServices.lifecycle === "Ended" ? "Released" : `${scopeServices.count}`;
}

export function computeGlobalCount(
  topView: TopView,
  uiData: BridgeUiSnapshot | null,
  actionsList: readonly BridgeActionInfo[] | null,
  actionSearch: string,
  perfData: BridgePerfSnapshot | null,
  patchData: BridgePatchCapabilities | null,
): string {
  if (topView === "ui") return uiData ? `${uiData.totalNodes} nodes` : "...";

  if (topView === "actions") {
    if (!actionsList) return "...";

    const q = actionSearch.trim().toLowerCase();
    const count = actionsList.filter(
      (a) =>
        !q ||
        a.name.toLowerCase().includes(q) ||
        a.description.toLowerCase().includes(q) ||
        (a.category ?? "").toLowerCase().includes(q),
    ).length;

    return String(count);
  }

  if (topView === "perf") return perfData ? `${perfData.summary.fps} FPS` : "...";

  if (topView === "patches") {
    if (!patchData) return "...";

    const mod = patchData.modules[0];

    return mod ? `gen ${mod.generation}` : "off";
  }

  return "";
}

export function findSelectedScope(graph: BridgeScopeGraph | null, id: number | null): BridgeScopeNode | null {
  if (!graph || id === null) return null;

  return graph.nodes.find((n) => n.id === id) ?? null;
}
