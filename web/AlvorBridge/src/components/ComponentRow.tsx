import { shortCompField, shortType } from "../lib/format";
import type { BridgeEntComponentInfo } from "../types/ents";
import { ValueEditor } from "./ValueEditor";
import { ValueTree } from "./ValueTree";

export interface ComponentRowProps {
  readonly comp: BridgeEntComponentInfo;
  readonly alive: boolean;
  readonly changed: boolean;
  readonly linkScopeId: number | null;
  readonly openTrees: ReadonlySet<string>;
  readonly onToggleTree: (key: string, open: boolean) => void;
  readonly onSelectLinkedEnt: (entId: string, scopeId: number | null) => void;
  readonly onCommit: (compName: string, payload: Readonly<{ value?: unknown; unset?: boolean }>) => void;
  readonly onEditError: (message: string) => void;
}

export function ComponentRow({
  comp,
  alive,
  changed,
  linkScopeId,
  openTrees,
  onToggleTree,
  onSelectLinkedEnt,
  onCommit,
  onEditError,
}: ComponentRowProps) {
  const canEdit = comp.editable && alive;

  return (
    <div className={`comp-row mono${changed ? " changed" : ""}`}>
      <div className="comp-key" title={`${comp.name} (${shortType(comp.valueType)})`}>
        <span>{shortCompField(comp.name)}</span>
        {comp.storage === "Archetypal" ? <span className="tag arch mono">Arch</span> : null}
      </div>
      <div className="comp-val">
        {canEdit ? (
          <ValueEditor comp={comp} onCommit={onCommit} onError={onEditError} />
        ) : (
          <ValueTree
            value={comp.value}
            displayHint={comp.display}
            treePath={comp.name}
            linkScopeId={linkScopeId}
            openTrees={openTrees}
            onToggleTree={onToggleTree}
            onSelectLinkedEnt={onSelectLinkedEnt}
          />
        )}
      </div>
    </div>
  );
}
