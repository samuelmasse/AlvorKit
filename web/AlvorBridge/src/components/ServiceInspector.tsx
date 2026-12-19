import { shortType } from "../lib/format";
import type { BridgeScopeServices } from "../types/session";

export interface ServiceInspectorProps {
  readonly scopeServices: BridgeScopeServices | null;
  readonly selectedServiceType: string | null;
  readonly onOpenEntsForService: (role: string, implementationType: string) => void;
  readonly onJumpToService: (scopeId: number, resolvedType: string) => void;
}

export function ServiceInspector({
  scopeServices,
  selectedServiceType,
  onOpenEntsForService,
  onJumpToService,
}: ServiceInspectorProps) {
  if (!scopeServices || !selectedServiceType) {
    return <div className="empty">Select a service from the list to inspect its dependencies and aliases.</div>;
  }

  const svc = scopeServices.services.find((s) => s.implementationType === selectedServiceType);

  if (!svc) {
    return <div className="empty">Selected service is not in this scope.</div>;
  }

  const canInspectEnts = svc.role === "ECS Arena" || svc.role === "ECS Bag";

  return (
    <>
      <div className="insp-banner">
        <div className="insp-title">
          <span className="tag mono">{svc.role}</span>
          <span className="mono">{shortType(svc.implementationType)}</span>
        </div>
        <div className="mono xs muted">{svc.implementationType}</div>
        <div className="row-flex">
          {svc.summary ? <span className="tag ent mono">{svc.summary}</span> : null}
          {canInspectEnts ? (
            <button className="primary mono" onClick={() => onOpenEntsForService(svc.role, svc.implementationType)}>
              Inspect Ents →
            </button>
          ) : null}
        </div>
      </div>

      <div className="svc-card">
        {svc.aliases.length > 0 ? (
          <div>
            <div className="svc-section-title">Aliases</div>
            <div className="pills">
              {svc.aliases.map((a) => (
                <span key={a} className="tag mono">
                  {a}
                </span>
              ))}
            </div>
          </div>
        ) : null}

        <div>
          <div className="svc-section-title">
            Dependencies{svc.dependencies.length > 0 ? ` (${svc.dependencies.length})` : ""}
          </div>
          {svc.dependencies.length === 0 ? (
            <span className="muted small">None</span>
          ) : (
            <div className="pills">
              {svc.dependencies.map((d, i) =>
                d.ownerScopeId !== null && d.resolvedType ? (
                  <button
                    key={`${d.parameterName}-${i}`}
                    className="link-chip mono"
                    onClick={() => {
                      if (d.ownerScopeId !== null && d.resolvedType) onJumpToService(d.ownerScopeId, d.resolvedType);
                    }}
                  >
                    {shortType(d.resolvedType)} <span className="muted">#{d.ownerScopeId}</span>
                  </button>
                ) : (
                  <span key={`${d.parameterName}-${i}`} className="tag mono muted">
                    {shortType(d.parameterType)}
                  </span>
                ),
              )}
            </div>
          )}
        </div>
      </div>
    </>
  );
}
