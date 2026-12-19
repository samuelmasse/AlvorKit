import type { EntsQueryParams } from "../api/http";
import { catColor, shortBag, shortType } from "../lib/format";
import type { BridgeScopeEnts, EntSortMode } from "../types/ents";
import type { BridgeDiffResult } from "../types/patchDiff";
import { DiffPanel } from "./DiffPanel";
import { EntsTable } from "./EntsTable";

export interface EntsExplorerProps {
  readonly selectedScopeId: number | null;
  readonly scopeEnts: BridgeScopeEnts | null;
  readonly entFetchError: string;
  readonly query: EntsQueryParams;
  readonly selectedEntId: string | null;
  readonly activeEntScopeId: number | null;
  readonly diffOpen: boolean;
  readonly activeDiff: BridgeDiffResult | null;
  readonly onUpdateQuery: (patch: Partial<Omit<EntsQueryParams, "limit">>) => void;
  readonly onSelectEnt: (entId: string, scopeId?: number) => void;
  readonly onReDiff: (scopeId: number, snapshotId: string) => void;
  readonly onCloseDiff: () => void;
}

function toSortMode(val: string): EntSortMode {
  if (val === "distance" || val === "id") return val;

  return "relevance";
}

export function EntsExplorer({
  selectedScopeId,
  scopeEnts,
  entFetchError,
  query,
  selectedEntId,
  activeEntScopeId,
  diffOpen,
  activeDiff,
  onUpdateQuery,
  onSelectEnt,
  onReDiff,
  onCloseDiff,
}: EntsExplorerProps) {
  const showDiff = diffOpen && activeDiff !== null && activeDiff.scopeId === selectedScopeId;
  const arenas = scopeEnts?.arenas ?? [];
  const comps = scopeEnts?.components ?? [];
  const cats = scopeEnts?.categories ?? [];
  const bags = (scopeEnts?.bags ?? []).filter((b) => b.count > 0);
  const totalArena = arenas.reduce((s, a) => s + a.allocated, 0);

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ gap: 6 }}>
          <input
            type="text"
            className="mono"
            style={{ flex: 1, minWidth: 110 }}
            placeholder="Search label, subtitle, kind, id, component..."
            value={query.search}
            onChange={(e) => onUpdateQuery({ search: e.target.value, offset: 0 })}
          />
          <select
            className="mono"
            title="Sort Ents"
            value={query.sort}
            onChange={(e) => onUpdateQuery({ sort: toSortMode(e.target.value), offset: 0 })}
          >
            <option value="relevance">Sort: Relevance</option>
            <option value="distance">Sort: Distance</option>
            <option value="id">Sort: ID</option>
          </select>
          {arenas.length > 1 && scopeEnts?.lifecycle !== "Ended" ? (
            <select
              className="mono"
              title="Filter arena"
              value={query.arena}
              onChange={(e) => onUpdateQuery({ arena: e.target.value, offset: 0 })}
            >
              <option value="">All arenas ({totalArena})</option>
              {arenas.map((a) => (
                <option key={a.name} value={a.name}>
                  {a.name} ({a.allocated})
                </option>
              ))}
            </select>
          ) : null}
          <select
            className="mono"
            style={{ maxWidth: 190 }}
            title="Filter by component"
            value={query.has}
            onChange={(e) => onUpdateQuery({ has: e.target.value, offset: 0 })}
          >
            <option value="">All components ({comps.length})</option>
            {comps.map((c) => (
              <option key={c.name} value={c.name}>
                {c.name} ({c.count})
              </option>
            ))}
          </select>
        </div>

        {!showDiff && scopeEnts && scopeEnts.lifecycle !== "Ended" && cats.length > 1 ? (
          <div className="bag-strip">
            <button
              className={`pill${!query.category ? " active" : ""}`}
              onClick={() => onUpdateQuery({ category: "", offset: 0 })}
            >
              All types
            </button>
            {cats.map((cat) => (
              <button
                key={cat}
                className={`pill${query.category === cat ? " active" : ""}`}
                onClick={() => onUpdateQuery({ category: cat, offset: 0 })}
              >
                <span className="cat-dot" style={{ background: catColor(cat) }} />
                {cat}
              </button>
            ))}
          </div>
        ) : null}

        {!showDiff && scopeEnts && scopeEnts.lifecycle !== "Ended" && bags.length > 0 ? (
          <div className="bag-strip">
            <button
              className={`pill${!query.bag ? " active" : ""}`}
              onClick={() => onUpdateQuery({ bag: "", offset: 0 })}
            >
              All bags ({totalArena})
            </button>
            {bags.map((b) => {
              const fullShort = shortType(b.type);

              return (
                <button
                  key={b.type}
                  className={`pill${query.bag === fullShort ? " active" : ""}`}
                  onClick={() => onUpdateQuery({ bag: fullShort, offset: 0 })}
                >
                  {shortBag(b.type)} {b.count}
                </button>
              );
            })}
          </div>
        ) : null}
      </div>

      {showDiff && activeDiff ? (
        <DiffPanel
          diff={activeDiff}
          onSelectEnt={(entId, sid) => onSelectEnt(entId, sid)}
          onReDiff={onReDiff}
          onClose={onCloseDiff}
        />
      ) : (
        <EntsTable
          selectedScopeId={selectedScopeId}
          scopeEnts={scopeEnts}
          entFetchError={entFetchError}
          limit={query.limit}
          offset={query.offset}
          selectedEntId={selectedEntId}
          activeEntScopeId={activeEntScopeId}
          onSelectEnt={(entId) => onSelectEnt(entId)}
          onPage={(offset) => onUpdateQuery({ offset })}
        />
      )}
    </div>
  );
}
