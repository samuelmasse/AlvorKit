import { useState, type ReactNode } from "react";
import { formatNum, shortCompField } from "../lib/format";
import { parseScalarInput } from "../lib/values";

export interface VecAxisItem {
  readonly axis: "x" | "y" | "z" | "w";
  readonly val: number;
}

export function VecEditor({
  compName,
  axes,
  unsetBtn,
  onCommit,
  onError,
}: {
  readonly compName: string;
  readonly axes: readonly VecAxisItem[];
  readonly unsetBtn: ReactNode;
  readonly onCommit: (compName: string, payload: Readonly<{ value?: unknown; unset?: boolean }>) => void;
  readonly onError: (message: string) => void;
}) {
  const [editing, setEditing] = useState(false);
  const [drafts, setDrafts] = useState<string[]>([]);

  const startEdit = () => {
    if (!editing) {
      setDrafts(axes.map((a) => formatNum(a.val)));
      setEditing(true);
    }
  };

  const finishEdit = () => {
    setEditing(false);
    const vals = drafts.map((d) => Number(d.trim()));

    if (vals.length !== axes.length || !vals.every(Number.isFinite)) {
      onError(`Invalid vector value for ${shortCompField(compName)}.`);

      return;
    }

    onCommit(compName, { value: vals });
  };

  return (
    <div className="edit-wrap">
      {axes.map((item, idx) => (
        <span key={item.axis} className="axis-pill">
          <span className={`axis-${item.axis}`}>{item.axis.toUpperCase()}</span>
          <input
            type="text"
            className="edit-input edit-num"
            value={editing ? (drafts[idx] ?? "") : formatNum(item.val)}
            onFocus={startEdit}
            onChange={(e) => {
              const next = [...drafts];
              next[idx] = e.target.value;
              setDrafts(next);
            }}
            onKeyDown={(e) => {
              if (e.key === "Enter") e.currentTarget.blur();
            }}
            onBlur={finishEdit}
          />
        </span>
      ))}
      {unsetBtn}
    </div>
  );
}

export function ScalarTextEditor({
  compName,
  valueType,
  cleanVal,
  unsetBtn,
  onCommit,
  onError,
}: {
  readonly compName: string;
  readonly valueType: string;
  readonly cleanVal: string;
  readonly unsetBtn: ReactNode;
  readonly onCommit: (compName: string, payload: Readonly<{ value?: unknown; unset?: boolean }>) => void;
  readonly onError: (message: string) => void;
}) {
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(cleanVal);
  const [orig, setOrig] = useState(cleanVal);

  const commit = () => {
    setEditing(false);

    if (draft === orig) return;

    const parsed = parseScalarInput(draft, valueType);

    if (!parsed.ok) {
      onError(parsed.error);

      return;
    }

    onCommit(compName, { value: parsed.value });
  };

  return (
    <div className="edit-wrap">
      <input
        type="text"
        className="edit-input"
        value={editing ? draft : cleanVal}
        onFocus={() => {
          setDraft(cleanVal);
          setOrig(cleanVal);
          setEditing(true);
        }}
        onChange={(e) => setDraft(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === "Enter") e.currentTarget.blur();
        }}
        onBlur={commit}
      />
      {unsetBtn}
    </div>
  );
}
