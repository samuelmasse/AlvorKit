import { formatNum } from "../lib/format";
import type { EntRefValue, Vec2Value, Vec3Value, Vec4Value } from "../types/ents";

export function VecPills({ value }: { readonly value: Vec2Value | Vec3Value | Vec4Value }) {
  return (
    <span className="vec-inline">
      <span className="axis-pill">
        <span className="axis-x">X</span>
        {formatNum(value.x)}
      </span>
      <span className="axis-pill">
        <span className="axis-y">Y</span>
        {formatNum(value.y)}
      </span>
      {"z" in value ? (
        <span className="axis-pill">
          <span className="axis-z">Z</span>
          {formatNum(value.z)}
        </span>
      ) : null}
      {"w" in value ? (
        <span className="axis-pill">
          <span className="axis-w">W</span>
          {formatNum(value.w)}
        </span>
      ) : null}
    </span>
  );
}

export function EntRefBadge({
  value,
  linkScopeId,
  onSelectLinkedEnt,
}: {
  readonly value: EntRefValue;
  readonly linkScopeId: number | null;
  readonly onSelectLinkedEnt: (entId: string, scopeId: number | null) => void;
}) {
  if (value.alive && value.id) {
    const targetId = value.id;

    return (
      <button className="link-chip mono" onClick={() => onSelectLinkedEnt(targetId, linkScopeId)}>
        → <strong>{targetId}</strong> {value.label ? <span>{value.label}</span> : null}{" "}
        {value.entKind ? <span className="xs muted">{value.entKind}</span> : null}
      </button>
    );
  }

  return <span className="val-null">{value.summary || "Disposed"}</span>;
}
