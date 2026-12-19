import { useRef } from "react";
import { BottomDrawer } from "./components/BottomDrawer";
import { ExplorerPane } from "./components/ExplorerPane";
import { InspectorPane } from "./components/InspectorPane";
import { JsonPanel } from "./components/JsonPanel";
import { ScopeRail } from "./components/ScopeRail";
import { TopBar } from "./components/TopBar";
import { useBridgeWorkspace } from "./hooks/useBridgeWorkspace";
import { useSplitter } from "./hooks/useSplitter";

export function App() {
  const scopePaneRef = useRef<HTMLElement | null>(null);
  const explorerPaneRef = useRef<HTMLElement | null>(null);
  const split1 = useSplitter(scopePaneRef, "x", 180, 420);
  const split2 = useSplitter(explorerPaneRef, "x", 300, 1000);
  const ws = useBridgeWorkspace();

  return (
    <div className="app">
      <TopBar
        connStatus={ws.stream.connStatus}
        session={ws.stream.session}
        graph={ws.stream.graph}
        heartbeatData={ws.stream.heartbeatData}
        patchData={ws.stream.patchData}
        clockState={ws.stream.clockState}
        topView={ws.topView}
        hasUi={ws.hasUi}
        hasActions={ws.hasActions}
        hasPatches={ws.hasPatches}
        onApplyClock={(cmd) => void ws.applyClockCmd(cmd)}
        onSelectTopView={ws.selectTopView}
      />

      {ws.topView === "json" ? (
        <JsonPanel
          jsonKind={ws.jsonKind}
          endpoint={ws.jsonPayload.endpoint}
          jsonText={ws.jsonPayload.jsonText}
          onSelectKind={ws.selectJsonKind}
        />
      ) : (
        <main className="deck">
          {ws.topView === "scopes" ? (
            <>
              <ScopeRail
                paneRef={scopePaneRef}
                widthPx={split1.sizePx}
                graph={ws.stream.graph}
                selectedId={ws.selectedId}
                showEnded={ws.showEnded}
                onToggleEnded={ws.setShowEnded}
                onSelectNode={ws.selectNode}
              />
              <div
                className={`splitter${split1.dragging ? " dragging" : ""}`}
                title="Drag to resize"
                onMouseDown={split1.onMouseDown}
              />
            </>
          ) : null}

          <ExplorerPane paneRef={explorerPaneRef} widthPx={split2.sizePx} ws={ws} />

          {ws.showInspector ? (
            <>
              <div
                className={`splitter${split2.dragging ? " dragging" : ""}`}
                title="Drag to resize"
                onMouseDown={split2.onMouseDown}
              />
              <InspectorPane
                topView={ws.topView}
                explorerTab={ws.explorerTab}
                scopeServices={ws.scopeData.scopeServices}
                selectedServiceType={ws.selectedServiceType}
                uiData={ws.ui.uiData}
                hasSpatial={ws.hasSpatial}
                inspector={ws.inspector}
                toast={ws.toast}
                onOpenEntsForService={ws.openEntsForService}
                onJumpToService={ws.jumpToService}
                onLocateEnt={(entId) => {
                  ws.setRequestedTab("spatial");
                  ws.spatial.locateEnt(entId);
                }}
                onSnapshotEnt={(sid, eid) => void ws.scopeData.captureScopeSnapshot(sid, eid)}
                onDeleteEnt={() =>
                  void ws.inspector.deleteSelected(() => {
                    if (ws.selectedId !== null) ws.scopeData.refreshEnts(ws.selectedId, false, false);
                  })
                }
                onOpenJsonEntDetail={() => {
                  ws.setRequestedTopView("json");
                  ws.setJsonKind("entDetail");
                }}
                onEditError={(msg) => ws.showToast(msg, false)}
              />
            </>
          ) : null}
        </main>
      )}

      <BottomDrawer
        timeline={ws.stream.timeline}
        logBuffer={ws.stream.logBuffer}
        clearedSeq={ws.stream.clearedSeq}
        clearedLogSeq={ws.stream.clearedLogSeq}
        eventFilter={ws.eventFilter}
        onEventFilterChange={ws.setEventFilter}
        onClearEvents={ws.stream.clearEvents}
        onClearLogs={ws.stream.clearLogs}
        onSelectEvent={(scopeId, svcTarget) => {
          if (svcTarget === "__patch__") {
            ws.selectTopView("patches");

            return;
          }

          if (ws.stream.graph?.nodes.some((n) => n.id === scopeId)) {
            ws.setRequestedTopView("scopes");
            if (svcTarget) ws.jumpToService(scopeId, svcTarget);
            else ws.selectNode(scopeId);
          }
        }}
      />
    </div>
  );
}
