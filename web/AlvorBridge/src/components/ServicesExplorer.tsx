import { roleBucket, shortType } from "../lib/format";
import type { BridgeScopeServices } from "../types/session";

export type ServiceCategory = "All" | "ECS" | "Services" | "Resources" | "Bound";

export interface ServicesExplorerProps {
  readonly scopeServices: BridgeScopeServices | null;
  readonly svcCategory: ServiceCategory;
  readonly svcSearch: string;
  readonly selectedServiceType: string | null;
  readonly onCategoryChange: (cat: ServiceCategory) => void;
  readonly onSearchChange: (val: string) => void;
  readonly onSelectService: (type: string) => void;
}

export function ServicesExplorer({
  scopeServices,
  svcCategory,
  svcSearch,
  selectedServiceType,
  onCategoryChange,
  onSearchChange,
  onSelectService,
}: ServicesExplorerProps) {
  const all = scopeServices && scopeServices.lifecycle !== "Ended" ? scopeServices.services : [];
  const counts: readonly (readonly [ServiceCategory, number])[] = [
    ["All", all.length],
    ["ECS", all.filter((s) => roleBucket(s.role) === "ECS").length],
    ["Services", all.filter((s) => roleBucket(s.role) === "Services").length],
    ["Resources", all.filter((s) => roleBucket(s.role) === "Resources").length],
    ["Bound", all.filter((s) => s.aliases.length > 0).length],
  ];

  const q = svcSearch.trim().toLowerCase();
  const filtered = all.filter((s) => {
    if (svcCategory === "Bound" && s.aliases.length === 0) return false;
    if (svcCategory !== "All" && svcCategory !== "Bound" && roleBucket(s.role) !== svcCategory) return false;
    if (!q) return true;

    return (
      s.implementationType.toLowerCase().includes(q) ||
      s.role.toLowerCase().includes(q) ||
      (s.summary?.toLowerCase().includes(q) ?? false) ||
      s.aliases.some((a) => a.toLowerCase().includes(q))
    );
  });

  return (
    <div className="flex-col-fill">
      <div className="pane-subbar">
        <div className="row-flex" style={{ gap: 6 }}>
          <input
            type="text"
            className="mono"
            style={{ flex: 1 }}
            placeholder="Filter services, roles, aliases..."
            value={svcSearch}
            onChange={(e) => onSearchChange(e.target.value)}
          />
        </div>
        {scopeServices && scopeServices.lifecycle !== "Ended" ? (
          <div className="pills">
            {counts
              .filter(([k, v]) => k === "All" || v > 0)
              .map(([k, v]) => (
                <button
                  key={k}
                  className={`pill${svcCategory === k ? " active" : ""}`}
                  onClick={() => onCategoryChange(k)}
                >
                  {k} ({v})
                </button>
              ))}
          </div>
        ) : null}
      </div>

      <div className="pane-scroll">
        {!scopeServices ? (
          <div className="empty">Select a scope to inspect its services.</div>
        ) : scopeServices.lifecycle === "Ended" ? (
          <div className="empty">This scope has ended; its cached instances were released.</div>
        ) : filtered.length === 0 ? (
          <div className="empty">No cached services match this filter.</div>
        ) : (
          <table className="data-table">
            <thead>
              <tr>
                <th style={{ width: "24%" }}>Role</th>
                <th style={{ width: "46%" }}>Service</th>
                <th style={{ width: "30%" }}>Summary</th>
              </tr>
            </thead>
            <tbody>
              {filtered.map((s) => {
                const isSel = s.implementationType === selectedServiceType;
                const roleCss = `role-${s.role.replace(/\s+/g, "-")}`;

                return (
                  <tr
                    key={s.implementationType}
                    className={isSel ? "selected" : undefined}
                    onClick={() => onSelectService(s.implementationType)}
                  >
                    <td>
                      <span className={`tag mono ${roleCss}`}>{s.role}</span>
                    </td>
                    <td className="mono">
                      <strong title={s.implementationType}>{shortType(s.implementationType)}</strong>
                    </td>
                    <td className="mono xs muted">{s.summary ?? ""}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        )}
      </div>
    </div>
  );
}
