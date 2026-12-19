import { formatNum } from "../lib/format";
import {
  isBoxValue,
  isEntArrayValue,
  isEntHandleValue,
  isEntRefValue,
  isMat4Value,
  isPlainRecord,
  isVec2Value,
  isVec3Value,
  isVec4Value,
  summarizeObject,
} from "../lib/values";
import { EntRefBadge, VecPills } from "./ValuePrimitives";

export interface ValueTreeProps {
  readonly value: unknown;
  readonly displayHint: string;
  readonly treePath: string;
  readonly linkScopeId: number | null;
  readonly openTrees: ReadonlySet<string>;
  readonly onToggleTree: (key: string, open: boolean) => void;
  readonly onSelectLinkedEnt: (entId: string, scopeId: number | null) => void;
}

export function ValueTree({
  value,
  displayHint,
  treePath,
  linkScopeId,
  openTrees,
  onToggleTree,
  onSelectLinkedEnt,
}: ValueTreeProps) {
  if (value === null || value === undefined) return <span className="val-null">null</span>;
  if (typeof value === "boolean") return <span className={value ? "val-true" : "val-false"}>{String(value)}</span>;
  if (typeof value === "number") return <span className="val-num">{formatNum(value)}</span>;
  if (typeof value === "string") return <span className="val-str">{value}</span>;

  const childProps = { linkScopeId, openTrees, onToggleTree, onSelectLinkedEnt };

  if (Array.isArray(value)) {
    if (value.length === 0) return <span className="val-null">[]</span>;

    const allScalar = value.every((x) => x === null || typeof x !== "object");

    if (allScalar && value.length <= 6) {
      return (
        <>
          [
          {value.map((x, i) => (
            <span key={i}>
              {i > 0 ? ", " : null}
              <ValueTree value={x} displayHint="" treePath={`${treePath}[${i}]`} {...childProps} />
            </span>
          ))}
          ]
        </>
      );
    }

    return (
      <details
        className="obj-tree"
        open={Boolean(treePath && openTrees.has(treePath))}
        onToggle={(e) => {
          if (treePath) onToggleTree(treePath, e.currentTarget.open);
        }}
      >
        <summary>{displayHint || `Array[${value.length}]`}</summary>
        <div className="kv-grid">
          {value.map((item, idx) => (
            <div key={idx} className="kv-row">
              <span className="kv-k">[{idx}]</span>
              <span className="kv-v">
                <ValueTree value={item} displayHint="" treePath={`${treePath}[${idx}]`} {...childProps} />
              </span>
            </div>
          ))}
        </div>
      </details>
    );
  }

  if (isVec2Value(value) || isVec3Value(value) || isVec4Value(value)) {
    return <VecPills value={value} />;
  }

  if (isMat4Value(value)) {
    return (
      <span className="row-flex">
        <span className="muted">Mat4 @</span>
        <ValueTree value={value.translation} displayHint="" treePath={`${treePath}.t`} {...childProps} />
      </span>
    );
  }

  if (isBoxValue(value)) {
    return (
      <div className="kv-grid">
        <div className="kv-row">
          <span className="kv-k">Min</span>
          <span className="kv-v">
            <ValueTree value={value.min} displayHint="" treePath={`${treePath}.min`} {...childProps} />
          </span>
        </div>
        <div className="kv-row">
          <span className="kv-k">Max</span>
          <span className="kv-v">
            <ValueTree value={value.max} displayHint="" treePath={`${treePath}.max`} {...childProps} />
          </span>
        </div>
      </div>
    );
  }

  if (isEntRefValue(value)) {
    return <EntRefBadge value={value} linkScopeId={linkScopeId} onSelectLinkedEnt={onSelectLinkedEnt} />;
  }

  if (isEntArrayValue(value)) {
    return (
      <div className="pills">
        {value.items.length === 0 ? (
          <span className="val-null">empty</span>
        ) : (
          value.items.map((item, i) => (
            <ValueTree key={i} value={item} displayHint="" treePath={`${treePath}[${i}]`} {...childProps} />
          ))
        )}
        {value.truncated ? <span className="xs muted">+{value.count - value.items.length} more</span> : null}
      </div>
    );
  }

  if (isEntHandleValue(value)) return <span className="muted">{value.summary || ""}</span>;

  if (isPlainRecord(value)) {
    const entries = Object.entries(value);

    if (entries.length === 0) return <span className="val-null">{"{}"}</span>;

    return (
      <details
        className="obj-tree"
        open={Boolean(treePath && openTrees.has(treePath))}
        onToggle={(e) => {
          if (treePath) onToggleTree(treePath, e.currentTarget.open);
        }}
      >
        <summary>
          <span className="trunc">{displayHint || summarizeObject(value, entries)}</span>{" "}
          <span className="xs muted">({entries.length})</span>
        </summary>
        <div className="kv-grid">
          {entries.map(([k, val]) => (
            <div key={k} className="kv-row">
              <span className="kv-k" title={k}>
                {k}
              </span>
              <span className="kv-v">
                <ValueTree value={val} displayHint="" treePath={`${treePath}.${k}`} {...childProps} />
              </span>
            </div>
          ))}
        </div>
      </details>
    );
  }

  return <>{String(value)}</>;
}
