import { isUiWrapperType, isVec2Value, isVec3Value, isVec4Value } from "../lib/values";
import type { BridgeEntComponentInfo } from "../types/ents";
import { ScalarTextEditor, VecEditor, type VecAxisItem } from "./ScalarEditors";

export interface ValueEditorProps {
  readonly comp: BridgeEntComponentInfo;
  readonly onCommit: (compName: string, payload: Readonly<{ value?: unknown; unset?: boolean }>) => void;
  readonly onError: (message: string) => void;
}

function readVecAxes(v: unknown): readonly VecAxisItem[] | null {
  if (isVec2Value(v)) {
    return [
      { axis: "x", val: v.x },
      { axis: "y", val: v.y },
    ];
  }

  if (isVec3Value(v)) {
    return [
      { axis: "x", val: v.x },
      { axis: "y", val: v.y },
      { axis: "z", val: v.z },
    ];
  }

  if (isVec4Value(v)) {
    return [
      { axis: "x", val: v.x },
      { axis: "y", val: v.y },
      { axis: "z", val: v.z },
      { axis: "w", val: v.w },
    ];
  }

  return null;
}

export function ValueEditor({ comp, onCommit, onError }: ValueEditorProps) {
  const unsetBtn =
    comp.storage === "Sparse" ? (
      <button className="edit-unset" title="Unset component" onClick={() => onCommit(comp.name, { unset: true })}>
        ×
      </button>
    ) : null;

  if (comp.enumValues && comp.enumValues.length > 0) {
    const cur = typeof comp.value === "string" ? comp.value : comp.display;
    const matched = comp.enumValues.find((o) => o.toLowerCase() === cur.toLowerCase()) ?? comp.enumValues[0] ?? "";

    return (
      <div className="edit-wrap">
        <select className="edit-input" value={matched} onChange={(e) => onCommit(comp.name, { value: e.target.value })}>
          {comp.enumValues.map((opt) => (
            <option key={opt} value={opt}>
              {opt}
            </option>
          ))}
        </select>
        {unsetBtn}
      </div>
    );
  }

  if (
    typeof comp.value === "boolean" ||
    (isUiWrapperType(comp.valueType) && comp.valueType.includes("System.Boolean"))
  ) {
    const checked = typeof comp.value === "boolean" ? comp.value : comp.display.toLowerCase() === "true";

    return (
      <div className="edit-wrap">
        <label className="edit-bool">
          <input type="checkbox" checked={checked} onChange={(e) => onCommit(comp.name, { value: e.target.checked })} />
          <span className={checked ? "val-true" : "val-false"}>{String(checked)}</span>
        </label>
        {unsetBtn}
      </div>
    );
  }

  const axes = readVecAxes(comp.value);

  if (axes) {
    return <VecEditor compName={comp.name} axes={axes} unsetBtn={unsetBtn} onCommit={onCommit} onError={onError} />;
  }

  const rawVal =
    typeof comp.value === "number" ? String(comp.value) : typeof comp.value === "string" ? comp.value : comp.display;
  const cleanVal =
    isUiWrapperType(comp.valueType) && rawVal.startsWith('"') && rawVal.endsWith('"') ? rawVal.slice(1, -1) : rawVal;

  return (
    <ScalarTextEditor
      compName={comp.name}
      valueType={comp.valueType}
      cleanVal={cleanVal}
      unsetBtn={unsetBtn}
      onCommit={onCommit}
      onError={onError}
    />
  );
}
