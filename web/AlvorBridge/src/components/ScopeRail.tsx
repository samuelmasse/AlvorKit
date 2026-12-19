import type { RefObject } from "react";
import { orderedNodes, shortAttr, shortType } from "../lib/format";
import type { BridgeScopeGraph } from "../types/session";

export interface ScopeRailProps {
  readonly paneRef: RefObject<HTMLElement | null>;
  readonly widthPx: number | null;
  readonly graph: BridgeScopeGraph | null;
  readonly selectedId: number | null;
  readonly showEnded: boolean;
  readonly onToggleEnded: (show: boolean) => void;
  readonly onSelectNode: (id: number) => void;
}

export function ScopeRail({
  paneRef,
  widthPx,
  graph,
  selectedId,
  showEnded,
  onToggleEnded,
  onSelectNode,
}: ScopeRailProps) {
  const list = graph ? orderedNodes(graph.nodes) : [];
  const sel = graph ? (graph.nodes.find((n) => n.id === selectedId) ?? null) : null;

  return (
    <aside
      ref={paneRef}
      className="pane pane-scopes"
      style={widthPx !== null ? { flex: `0 0 ${widthPx}px` } : undefined}
    >
      <div className="pane-head">
        <strong className="small">Scopes</strong>
        <label className="toggle xs" title="Show recently ended scopes">
          <input type="checkbox" checked={showEnded} onChange={(e) => onToggleEnded(e.target.checked)} />
          Ended
        </label>
      </div>
      <div className="pane-scroll tree">
        {list.map(({ node, depth }) => {
          const isSel = node.id === selectedId;
          const isEnded = node.lifecycle === "Ended";
          const pad = 7 + depth * 14;

          return (
            <button
              key={node.id}
              className={`node${isSel ? " selected" : ""}${isEnded ? " ended" : ""}`}
              style={{ paddingLeft: `${pad}px` }}
              onClick={() => onSelectNode(node.id)}
            >
              <span className="row-flex trunc">
                {depth > 0 ? <span className="mono muted">└</span> : null}
                <span className={`ndot ${node.lifecycle}`} />
                <span className="mono small trunc">
                  <strong>{shortType(node.scopeType)}</strong>
                </span>
                {node.label ? <span className="xs muted trunc">{node.label}</span> : null}
              </span>
              <span className="row-flex mono" style={{ gap: 4, flex: "0 0 auto" }}>
                {!isEnded && node.entCount > 0 ? <span className="tag ent mono">{node.entCount}e</span> : null}
                {!isEnded ? (
                  <span className="tag mono muted">{node.serviceCount}s</span>
                ) : (
                  <span className="xs muted">Ended</span>
                )}
              </span>
            </button>
          );
        })}
      </div>
      <div className="pane-foot mono">
        {sel ? (
          <div className="scope-meta">
            <span>Scope</span>
            <strong className="trunc">
              #{sel.id} {shortType(sel.scopeType)}
            </strong>
            <span>Attr</span>
            <strong className="trunc">{sel.attributeType ? `[${shortAttr(sel.attributeType)}]` : "none"}</strong>
            <span>State</span>
            <strong>
              {sel.lifecycle} · rev {sel.createdRevision}→{sel.changedRevision}
            </strong>
          </div>
        ) : null}
      </div>
    </aside>
  );
}
