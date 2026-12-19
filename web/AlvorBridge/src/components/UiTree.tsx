import type { RefObject } from "react";
import { activeUiSurfaces, isUiNodeEmpty } from "../lib/uiHelpers";
import type { BridgeUiNode, BridgeUiSnapshot } from "../types/ui";

const DISPLAY_STATES = new Set(["hovered", "focused", "pressed", "selected", "floating", "disabled"]);

export interface UiTreeProps {
  readonly treeWrapRef: RefObject<HTMLDivElement | null>;
  readonly uiData: BridgeUiSnapshot | null;
  readonly surfaceFilter: number;
  readonly hideEmpty: boolean;
  readonly treeSearch: string;
  readonly collapsedNodes: ReadonlySet<string>;
  readonly selectedEntId: string | null;
  readonly activeEntScopeId: number | null;
  readonly hoveredId: string | null;
  readonly onSearchChange: (val: string) => void;
  readonly onExpandAll: () => void;
  readonly onCollapseAll: () => void;
  readonly onToggleCollapse: (id: string) => void;
  readonly onHoverNode: (id: string | null) => void;
  readonly onSelectNode: (id: string) => void;
}

interface VisibleUiRow {
  readonly node: BridgeUiNode;
  readonly empty: boolean;
  readonly isParent: boolean;
}

export function UiTree({
  treeWrapRef,
  uiData,
  surfaceFilter,
  hideEmpty,
  treeSearch,
  collapsedNodes,
  selectedEntId,
  activeEntScopeId,
  hoveredId,
  onSearchChange,
  onExpandAll,
  onCollapseAll,
  onToggleCollapse,
  onHoverNode,
  onSelectNode,
}: UiTreeProps) {
  const q = treeSearch.trim().toLowerCase();
  const visibleRows: VisibleUiRow[] = [];

  if (uiData?.hasUi && uiData.surfaces.length > 0) {
    for (const s of activeUiSurfaces(uiData, surfaceFilter)) {
      const byId = new Map(s.nodes.map((n) => [n.id, n]));
      const hasChildren = new Set<string>();

      for (const n of s.nodes) {
        if (n.parentId) hasChildren.add(n.parentId);
      }

      for (const n of s.nodes) {
        const empty = isUiNodeEmpty(n);

        if (hideEmpty && empty && !q && n.depth > 0 && n.childCount === 0) continue;

        if (q) {
          const hay =
            `${n.id} ${n.kind} ${n.label} ${n.text ?? ""} ${n.states.join(" ")} ${n.layout ?? ""} ${n.alignment ?? ""}`.toLowerCase();

          if (!hay.includes(q)) continue;
        } else {
          let ancId = n.parentId;
          let hidden = false;

          while (ancId) {
            if (collapsedNodes.has(ancId)) {
              hidden = true;
              break;
            }
            ancId = byId.get(ancId)?.parentId ?? null;
          }

          if (hidden) continue;
        }

        visibleRows.push({ node: n, empty, isParent: hasChildren.has(n.id) });
      }
    }
  }

  return (
    <div className="ui-tree-pane">
      <div className="ui-tree-bar">
        <input
          type="text"
          className="mono"
          style={{ flex: 1, minWidth: 120 }}
          placeholder="Filter UI tree by label, text, kind, id, state..."
          value={treeSearch}
          onChange={(e) => onSearchChange(e.target.value)}
        />
        <button onClick={onExpandAll}>Expand</button>
        <button onClick={onCollapseAll}>Collapse</button>
      </div>

      <div ref={treeWrapRef} className="pane-scroll">
        {!uiData ? (
          <div className="empty">Loading live UI tree...</div>
        ) : !uiData.hasUi || uiData.surfaces.length === 0 ? (
          <div className="empty">No active UI runtime found in this scope hierarchy.</div>
        ) : visibleRows.length === 0 ? (
          <div className="empty">No UI nodes match the active filter.</div>
        ) : (
          visibleRows.map(({ node: n, empty, isParent }) => {
            const isSel = selectedEntId === n.id && activeEntScopeId === uiData.uiScopeId;
            const isHov = hoveredId === n.id;
            const padLeft = 8 + (q ? 0 : n.depth * 14);
            const collapsed = collapsedNodes.has(n.id);
            const dims = `${Math.round(n.rect[2])}×${Math.round(n.rect[3])}`;
            const pos = `@(${Math.round(n.rect[0])},${Math.round(n.rect[1])})`;
            const tip = `${n.kind} ${n.label} ${dims} ${pos} [${n.id}]`;

            return (
              <div
                key={n.id}
                className={`ui-tree-row${isSel ? " selected" : ""}${isHov ? " hovered" : ""}${empty ? " empty-node" : ""}`}
                data-ui-id={n.id}
                style={{ paddingLeft: `${padLeft}px` }}
                title={tip}
                onMouseEnter={() => onHoverNode(n.id)}
                onMouseLeave={() => onHoverNode(null)}
                onClick={() => onSelectNode(n.id)}
              >
                <span className="row-flex trunc" style={{ gap: 5 }}>
                  {isParent && !q ? (
                    <span
                      className="ui-caret"
                      onClick={(e) => {
                        e.stopPropagation();
                        onToggleCollapse(n.id);
                      }}
                    >
                      {collapsed ? "▸" : "▾"}
                    </span>
                  ) : (
                    <span className="ui-caret" />
                  )}
                  <span className={`tag uk-${n.kind}`}>{n.kind}</span>
                  <span className="ent-title trunc">{n.label}</span>
                  {n.states
                    .filter((st) => DISPLAY_STATES.has(st))
                    .map((st) => (
                      <span key={st} className={`ui-st st-${st}`}>
                        {st.slice(0, 3).toUpperCase()}
                      </span>
                    ))}
                </span>
                <span className="row-flex mono xs muted" style={{ gap: 8, flex: "0 0 auto" }}>
                  <span>{dims}</span>
                  <span>{n.id}</span>
                </span>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
