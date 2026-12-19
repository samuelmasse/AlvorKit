import { catColor, formatDist, shortBag } from "../lib/format";
import type { BridgeScopeEnts } from "../types/ents";

export interface EntsTableProps {
  readonly selectedScopeId: number | null;
  readonly scopeEnts: BridgeScopeEnts | null;
  readonly entFetchError: string;
  readonly limit: number;
  readonly offset: number;
  readonly selectedEntId: string | null;
  readonly activeEntScopeId: number | null;
  readonly onSelectEnt: (entId: string) => void;
  readonly onPage: (nextOffset: number) => void;
}

export function EntsTable({
  selectedScopeId,
  scopeEnts,
  entFetchError,
  limit,
  offset,
  selectedEntId,
  activeEntScopeId,
  onSelectEnt,
  onPage,
}: EntsTableProps) {
  const arenas = scopeEnts?.arenas ?? [];
  const ents = scopeEnts?.ents ?? [];
  const showDist = Boolean(scopeEnts?.hasSpatial);

  return (
    <>
      <div className="pane-scroll">
        {!scopeEnts ? (
          <div className={entFetchError ? "empty mono" : "empty"}>
            {entFetchError ? `Failed to load Ents: ${entFetchError}` : "Loading Ents..."}
          </div>
        ) : scopeEnts.lifecycle === "Ended" ? (
          <div className="empty">This scope has ended; its arenas were disposed.</div>
        ) : ents.length === 0 ? (
          <div className="empty">
            {arenas.length === 0 && scopeEnts.bags.length === 0
              ? "No Ent arenas in this scope. Switch to Services to inspect this scope."
              : "No live Ents match the current filter."}
          </div>
        ) : (
          <table className="data-table">
            <thead>
              <tr>
                <th style={{ width: showDist ? "52%" : "56%" }}>Ent</th>
                <th style={{ width: "14%" }}>ID</th>
                {showDist ? <th style={{ width: "12%", textAlign: "right" }}>Dist</th> : null}
                <th style={{ width: showDist ? "14%" : "20%" }}>Bags</th>
                <th style={{ width: "8%", textAlign: "right" }}>#</th>
              </tr>
            </thead>
            <tbody>
              {ents.map((e) => {
                const isSel = e.id === selectedEntId && activeEntScopeId === selectedScopeId;
                const primary = e.label || (e.summary && e.summary !== "Ent { }" ? e.summary : e.id);
                const cat = (e.category || "prop").toLowerCase();
                const tip = e.subtitle ? `${primary} — ${e.subtitle}` : primary;

                return (
                  <tr
                    key={e.id}
                    className={`${isSel ? "selected " : ""}${e.isPlayer ? "player-row" : ""}`.trim() || undefined}
                    onClick={() => onSelectEnt(e.id)}
                  >
                    <td style={{ width: showDist ? "52%" : "56%" }} title={tip}>
                      <div className="row-flex" style={{ gap: 6 }}>
                        {e.isPlayer ? (
                          <span style={{ color: "var(--cat-player)", fontWeight: 700 }} title="Active Player">
                            ★
                          </span>
                        ) : null}
                        <span className="cat-dot" style={{ background: catColor(cat) }} title={cat} />
                        {e.kind ? <span className={`tag cat-${cat}`}>{e.kind}</span> : null}
                        <span className="ent-title trunc">{primary}</span>
                        {e.subtitle ? <span className="ent-sub mono">{e.subtitle}</span> : null}
                      </div>
                    </td>
                    <td className="mono xs muted" style={{ width: "14%" }}>
                      {e.id}
                    </td>
                    {showDist ? (
                      <td className="mono xs muted" style={{ width: "12%", textAlign: "right" }}>
                        {formatDist(e.distance)}
                      </td>
                    ) : null}
                    <td style={{ width: showDist ? "14%" : "20%" }}>
                      {e.bags.slice(0, 2).map((b) => (
                        <span key={b} className="tag bag mono" style={{ marginRight: 4 }}>
                          {shortBag(b)}
                        </span>
                      ))}
                      {e.bags.length > 2 ? <span className="xs muted">+{e.bags.length - 2}</span> : null}
                    </td>
                    <td className="mono xs muted" style={{ width: "8%", textAlign: "right" }}>
                      {e.componentCount}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        )}
      </div>

      {scopeEnts && scopeEnts.lifecycle !== "Ended" && scopeEnts.matched > limit ? (
        <div className="pane-foot mono">
          <span>
            {scopeEnts.offset + 1}–{Math.min(scopeEnts.offset + ents.length, scopeEnts.matched)} of {scopeEnts.matched}
          </span>
          <span className="row-flex">
            <button disabled={scopeEnts.offset <= 0} onClick={() => onPage(Math.max(0, offset - limit))}>
              Prev
            </button>
            <button
              disabled={scopeEnts.offset + ents.length >= scopeEnts.matched}
              onClick={() => onPage(offset + limit)}
            >
              Next
            </button>
          </span>
        </div>
      ) : null}
    </>
  );
}
