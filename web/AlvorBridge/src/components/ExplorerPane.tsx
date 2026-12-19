import type { RefObject } from "react";
import type { BridgeWorkspace } from "../hooks/useBridgeWorkspace";
import { ActionsExplorer } from "./ActionsExplorer";
import { EntsExplorer } from "./EntsExplorer";
import { ExplorerHeader } from "./ExplorerHeader";
import { GpuExplorer } from "./GpuExplorer";
import { PatchesExplorer } from "./PatchesExplorer";
import { PerfExplorer } from "./PerfExplorer";
import { SectionsExplorer } from "./SectionsExplorer";
import { ServicesExplorer } from "./ServicesExplorer";
import { SpatialExplorer } from "./SpatialExplorer";
import { UiExplorer } from "./UiExplorer";

export interface ExplorerPaneProps {
  readonly paneRef: RefObject<HTMLElement | null>;
  readonly widthPx: number | null;
  readonly ws: BridgeWorkspace;
}

export function ExplorerPane({ paneRef, widthPx, ws }: ExplorerPaneProps) {
  const { topView, explorerTab, selectedId, scopeData, spatial, ui, globals, inspector, stream } = ws;

  return (
    <section
      ref={paneRef}
      className={`pane pane-explorer${!ws.showInspector ? " full-width" : ""}`}
      style={ws.showInspector && widthPx !== null ? { flex: `0 0 ${widthPx}px` } : undefined}
    >
      <ExplorerHeader
        topView={topView}
        selectedScope={ws.selScope}
        explorerTab={explorerTab}
        explorerCount={ws.explorerCount}
        globalCount={ws.globalCount}
        hasEnts={ws.hasEnts}
        hasSpatial={ws.hasSpatial}
        hasGpu={ws.hasGpu}
        hasSections={ws.sections.length > 0}
        playerEntId={ws.playerEntId}
        latestSnapshot={selectedId !== null ? (scopeData.scopeSnapshots.get(selectedId) ?? null) : null}
        entRateMs={scopeData.entRateMs}
        onSelectTab={ws.selectTab}
        onJumpPlayer={() => {
          if (!ws.playerEntId) return;

          if (explorerTab === "services") ws.setRequestedTab("ents");
          inspector.selectEnt(ws.playerEntId, false, selectedId);

          if (explorerTab === "spatial") {
            if (spatial.mode === "freecam") spatial.resetCamera(true);
            else if (spatial.mode === "top") {
              spatial.topCamRef.current.panX = 0;
              spatial.topCamRef.current.panY = 0;
            }
          }
        }}
        onSnapshotScope={() => void scopeData.captureScopeSnapshot(selectedId, null)}
        onDiffScope={() => {
          const snap = selectedId !== null ? scopeData.scopeSnapshots.get(selectedId) : undefined;
          void scopeData.runScopeDiff(selectedId, snap?.snapshotId ?? null);
          ws.setRequestedTab("ents");
        }}
        onChangeEntRate={scopeData.setEntRateMs}
        onRefreshEnts={() => {
          scopeData.refreshEnts(selectedId, false, false);
          if (inspector.selectedEntId) inspector.refreshDetail(false);
        }}
      />

      {topView === "scopes" && explorerTab === "ents" ? (
        <EntsExplorer
          selectedScopeId={selectedId}
          scopeEnts={scopeData.scopeEnts}
          entFetchError={scopeData.entFetchError}
          query={scopeData.entQuery}
          selectedEntId={inspector.selectedEntId}
          activeEntScopeId={ws.activeEntScopeId}
          diffOpen={scopeData.diffOpen}
          activeDiff={scopeData.activeDiff}
          onUpdateQuery={(patch) => scopeData.updateEntQuery(patch, selectedId)}
          onSelectEnt={(entId, sid) => inspector.selectEnt(entId, false, sid ?? selectedId)}
          onReDiff={(sid, snapId) => void scopeData.runScopeDiff(sid, snapId)}
          onCloseDiff={() => scopeData.setDiffOpen(false)}
        />
      ) : null}

      {topView === "scopes" && explorerTab === "spatial" ? (
        <SpatialExplorer
          spatial={spatial}
          selectedEntId={inspector.selectedEntId}
          playerEntId={ws.playerEntId}
          onSelectEnt={(entId) => inspector.selectEnt(entId, false, selectedId)}
        />
      ) : null}

      {topView === "scopes" && explorerTab === "gpu" ? (
        <GpuExplorer gpuData={scopeData.gpuData} onRefresh={() => scopeData.refreshGpu(selectedId)} />
      ) : null}

      {topView === "scopes" && explorerTab === "sections" ? (
        <SectionsExplorer
          sections={ws.sections}
          activeSectionName={scopeData.activeSectionName}
          sectionData={scopeData.sectionData}
          sectionSearch={scopeData.sectionSearch}
          onSelectSection={(name) => scopeData.selectSection(selectedId, name)}
          onSearchChange={scopeData.setSectionSearch}
          onRefresh={() => scopeData.refreshSection(selectedId)}
        />
      ) : null}

      {topView === "scopes" && explorerTab === "services" ? (
        <ServicesExplorer
          scopeServices={scopeData.scopeServices}
          svcCategory={ws.svcCategory}
          svcSearch={ws.svcSearch}
          selectedServiceType={ws.selectedServiceType}
          onCategoryChange={ws.setSvcCategory}
          onSearchChange={ws.setSvcSearch}
          onSelectService={ws.setSelectedServiceType}
        />
      ) : null}

      {topView === "ui" ? (
        <UiExplorer
          ui={ui}
          selectedEntId={inspector.selectedEntId}
          activeEntScopeId={ws.activeEntScopeId}
          onSelectEnt={(entId, scopeId) => inspector.selectEnt(entId, false, scopeId)}
        />
      ) : null}

      {topView === "actions" ? (
        <ActionsExplorer
          actionsList={globals.actionsList}
          actionSearch={globals.actionSearch}
          actionOutputs={globals.actionOutputs}
          onSearchChange={globals.setActionSearch}
          onRefresh={globals.refreshActions}
          onRunAction={(name, args) =>
            void globals.runAction(name, args, () => {
              if (stream.session?.hasClock) stream.refreshClock();
            })
          }
          onValidationError={globals.setActionError}
        />
      ) : null}

      {topView === "perf" ? (
        <PerfExplorer
          perfData={globals.perfData}
          perfRateMs={globals.perfRateMs}
          onRateChange={globals.setPerfRateMs}
          onRefresh={() => globals.refreshPerf(false)}
        />
      ) : null}

      {topView === "patches" ? <PatchesExplorer patchData={stream.patchData} onRefresh={stream.refreshPatch} /> : null}
    </section>
  );
}
