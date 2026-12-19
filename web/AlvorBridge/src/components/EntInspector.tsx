import { formatNum, shortBag, shortGroup } from "../lib/format";
import { findUiNodeById } from "../lib/uiHelpers";
import type { BridgeEntComponentInfo, BridgeEntDetail } from "../types/ents";
import type { BridgeUiSnapshot } from "../types/ui";
import { ComponentRow } from "./ComponentRow";

export interface EntInspectorProps {
  readonly entDetail: BridgeEntDetail;
  readonly uiData: BridgeUiSnapshot | null;
  readonly compFilter: string;
  readonly collapsedGroups: ReadonlySet<string>;
  readonly openTrees: ReadonlySet<string>;
  readonly changedComps: ReadonlySet<string>;
  readonly onCompFilterChange: (val: string) => void;
  readonly onToggleGroup: (name: string) => void;
  readonly onSetAllGroups: (collapse: boolean) => void;
  readonly onToggleTree: (key: string, open: boolean) => void;
  readonly onSelectLinkedEnt: (entId: string, scopeId: number | null) => void;
  readonly onCommitComponent: (compName: string, payload: Readonly<{ value?: unknown; unset?: boolean }>) => void;
  readonly onEditError: (message: string) => void;
}

export function EntInspector({
  entDetail,
  uiData,
  compFilter,
  collapsedGroups,
  openTrees,
  changedComps,
  onCompFilterChange,
  onToggleGroup,
  onSetAllGroups,
  onToggleTree,
  onSelectLinkedEnt,
  onCommitComponent,
  onEditError,
}: EntInspectorProps) {
  const filterQ = compFilter.trim().toLowerCase();
  const grouped = new Map<string, BridgeEntComponentInfo[]>();

  for (const c of entDetail.components) {
    if (filterQ && !c.name.toLowerCase().includes(filterQ) && !c.display.toLowerCase().includes(filterQ)) continue;

    const g = shortGroup(c.group);
    const list = grouped.get(g);
    if (list) list.push(c);
    else grouped.set(g, [c]);
  }

  const title =
    entDetail.label || (entDetail.summary && entDetail.summary !== "Ent { }" ? entDetail.summary : entDetail.id);
  const cat = (entDetail.category || "prop").toLowerCase();
  const uiMatch = uiData && entDetail.scopeId === uiData.uiScopeId ? findUiNodeById(uiData, entDetail.id) : null;

  return (
    <>
      <div className="insp-banner">
        <div className="insp-title">
          {entDetail.isPlayer ? <span className="tag cat-player">★ Player</span> : null}
          {entDetail.kind ? <span className={`tag cat-${cat}`}>{entDetail.kind}</span> : null}
          {!entDetail.alive ? <span className="tag cat-enemy">Disposed</span> : null}
          <span>{title}</span>
          <span className="mono small muted">{entDetail.id}</span>
        </div>

        {entDetail.subtitle ? <div className="mono small muted">{entDetail.subtitle}</div> : null}

        <div className="pills">
          {entDetail.arenaName ? <span className="tag ent mono">{entDetail.arenaName}</span> : null}
          {entDetail.position ? (
            <span className="tag mono muted">Pos ({entDetail.position.map((n) => formatNum(n)).join(", ")})</span>
          ) : null}
          {entDetail.bags.map((b) => (
            <span key={b} className="tag bag mono">
              {shortBag(b)}
            </span>
          ))}
          <span className="xs muted mono">{entDetail.componentCount} components</span>
        </div>

        {uiMatch ? (
          <div className="ui-boxmodel mono">
            <span className="ui-bm-chip">
              <span className="ui-bm-swatch" style={{ background: "#58a6ff" }} />
              Rect {Math.round(uiMatch.node.rect[2])}×{Math.round(uiMatch.node.rect[3])} @ (
              {Math.round(uiMatch.node.rect[0])},{Math.round(uiMatch.node.rect[1])})
            </span>
            <span className="ui-bm-chip">
              <span className="ui-bm-swatch" style={{ background: "#c4b5fd" }} />
              {uiMatch.surface.name} · {Math.round(uiMatch.node.screenRect[2])}×{Math.round(uiMatch.node.screenRect[3])}{" "}
              px
            </span>
            <span className="ui-bm-chip">
              <span className="ui-bm-swatch" style={{ background: "#93c47d" }} />
              Padding ({uiMatch.node.padding ? uiMatch.node.padding.map((v) => Math.round(v)).join(", ") : "0"})
            </span>
            <span className="ui-bm-chip">
              <span className="ui-bm-swatch" style={{ background: "#f6b26b" }} />
              Margin ({uiMatch.node.margin ? uiMatch.node.margin.map((v) => Math.round(v)).join(", ") : "0"})
            </span>
          </div>
        ) : null}

        <div className="row-flex" style={{ marginTop: 2 }}>
          <input
            type="text"
            className="mono"
            style={{ flex: 1 }}
            placeholder="Filter components or values..."
            value={compFilter}
            onChange={(e) => onCompFilterChange(e.target.value)}
          />
          <button onClick={() => onSetAllGroups(false)}>Expand</button>
          <button onClick={() => onSetAllGroups(true)}>Collapse</button>
        </div>
      </div>

      {grouped.size === 0 ? (
        <div className="empty">No components match filter.</div>
      ) : (
        Array.from(grouped.entries()).map(([groupName, list]) => {
          const isClosed = collapsedGroups.has(groupName);

          return (
            <div key={groupName} className="comp-group">
              <button className="comp-group-head mono" onClick={() => onToggleGroup(groupName)}>
                <span>
                  {isClosed ? "▸" : "▾"} {groupName}
                </span>
                <span className="xs muted">{list.length}</span>
              </button>
              {!isClosed ? (
                <div className="comp-rows">
                  {list.map((c) => (
                    <ComponentRow
                      key={c.name}
                      comp={c}
                      alive={entDetail.alive}
                      changed={changedComps.has(c.name)}
                      linkScopeId={entDetail.scopeId}
                      openTrees={openTrees}
                      onToggleTree={onToggleTree}
                      onSelectLinkedEnt={onSelectLinkedEnt}
                      onCommit={onCommitComponent}
                      onEditError={onEditError}
                    />
                  ))}
                </div>
              ) : null}
            </div>
          );
        })
      )}
    </>
  );
}
