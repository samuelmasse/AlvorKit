import { isPlainRecord } from "../lib/values";
import type { BridgeSectionInfo } from "../types/ents";
import type { BridgeSectionData } from "../types/telemetry";

interface MixedTable {
  readonly title: string;
  readonly columns: readonly string[];
  readonly rows: readonly (readonly unknown[])[];
}

function readMixedTables(raw: unknown): MixedTable[] {
  if (!Array.isArray(raw)) return [];

  const out: MixedTable[] = [];

  for (const item of raw) {
    if (!isPlainRecord(item)) continue;

    const title = typeof item.title === "string" ? item.title : "";
    const columns = Array.isArray(item.columns) ? item.columns.map((c) => String(c ?? "")) : [];
    const rows = Array.isArray(item.rows) ? item.rows.filter(Array.isArray) : [];
    out.push({ title, columns, rows });
  }

  return out;
}

export interface SectionsExplorerProps {
  readonly sections: readonly BridgeSectionInfo[];
  readonly activeSectionName: string;
  readonly sectionData: BridgeSectionData | null;
  readonly sectionSearch: string;
  readonly onSelectSection: (name: string) => void;
  readonly onSearchChange: (val: string) => void;
  readonly onRefresh: () => void;
}

export function SectionsExplorer({
  sections,
  activeSectionName,
  sectionData,
  sectionSearch,
  onSelectSection,
  onSearchChange,
  onRefresh,
}: SectionsExplorerProps) {
  const q = sectionSearch.trim().toLowerCase();

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ justifyContent: "space-between", gap: 6 }}>
          <div className="pills">
            {sections.map((s) => (
              <button
                key={s.name}
                className={`pill${activeSectionName === s.name ? " active" : ""}`}
                onClick={() => onSelectSection(s.name)}
              >
                {s.title}
              </button>
            ))}
          </div>
          <div className="row-flex">
            <input
              type="text"
              className="mono"
              style={{ width: 180 }}
              placeholder="Filter rows..."
              value={sectionSearch}
              onChange={(e) => onSearchChange(e.target.value)}
            />
            <button onClick={onRefresh}>Refresh</button>
          </div>
        </div>
      </div>

      <div className="pane-scroll panel-pad">
        {sections.length === 0 ? (
          <div className="empty">No custom runtime sections registered for this scope.</div>
        ) : !sectionData || sectionData.name !== activeSectionName ? (
          <div className="empty">Loading section...</div>
        ) : sectionData.kind === "kv" && isPlainRecord(sectionData.payload) ? (
          <table className="data-table">
            <thead>
              <tr>
                <th style={{ width: "36%" }}>Field</th>
                <th style={{ width: "64%" }}>Value</th>
              </tr>
            </thead>
            <tbody>
              {Object.entries(sectionData.payload)
                .filter(([k, v]) => !q || `${k} ${String(v ?? "")}`.toLowerCase().includes(q))
                .map(([k, v]) => (
                  <tr key={k} style={{ cursor: "default" }}>
                    <td className="mono muted">{k}</td>
                    <td className="mono">{v === null || v === undefined ? "null" : String(v)}</td>
                  </tr>
                ))}
            </tbody>
          </table>
        ) : sectionData.kind === "mixed" && isPlainRecord(sectionData.payload) ? (
          <>
            {isPlainRecord(sectionData.payload.summary) ? (
              <div className="stat-grid mono">
                {Object.entries(sectionData.payload.summary).map(([k, v]) => (
                  <div key={k} className="stat-card">
                    <span className="stat-label">{k}</span>
                    <span className="stat-val">{String(v ?? "")}</span>
                  </div>
                ))}
              </div>
            ) : null}
            {readMixedTables(sectionData.payload.tables).map((t, ti) => {
              const filteredRows = t.rows.filter(
                (r) =>
                  !q ||
                  r.some((cell) =>
                    String(cell ?? "")
                      .toLowerCase()
                      .includes(q),
                  ),
              );

              return (
                <div key={`${t.title}-${ti}`}>
                  <div className="svc-section-title">
                    {t.title} ({filteredRows.length})
                  </div>
                  <table className="data-table">
                    <thead>
                      <tr>
                        {t.columns.map((c, ci) => (
                          <th key={`${c}-${ci}`}>{c}</th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {filteredRows.slice(0, 250).map((r, ri) => (
                        <tr key={ri} style={{ cursor: "default" }}>
                          {r.map((cell, ci) => {
                            const text = String(cell ?? "");

                            return (
                              <td key={ci} className="mono xs" title={text}>
                                {text}
                              </td>
                            );
                          })}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              );
            })}
          </>
        ) : (
          <pre className="json-pre mono" style={{ border: "1px solid var(--border)", borderRadius: 6 }}>
            {JSON.stringify(sectionData.payload, null, 2)}
          </pre>
        )}
      </div>
    </div>
  );
}
