import { useState } from "react";
import type { ActionOutputEntry, BridgeActionInfo } from "../types/telemetry";

export interface ActionCardProps {
  readonly action: BridgeActionInfo;
  readonly output: ActionOutputEntry | undefined;
  readonly onRun: (name: string, args: Readonly<Record<string, unknown>>) => void;
  readonly onValidationError: (name: string, message: string) => void;
}

function buildInitialValues(action: BridgeActionInfo): Record<string, string> {
  const initial: Record<string, string> = {};

  for (const p of action.params) {
    if (p.options && p.options.length > 0) {
      initial[p.name] = p.required ? (p.options[0] ?? "") : "";
    } else if (p.type === "bool") {
      initial[p.name] = "true";
    } else {
      initial[p.name] = "";
    }
  }

  return initial;
}

export function ActionCard({ action, output, onRun, onValidationError }: ActionCardProps) {
  const [values, setValues] = useState<Record<string, string>>(() => buildInitialValues(action));

  const handleRun = () => {
    const args: Record<string, unknown> = {};

    for (const p of action.params) {
      const raw = (values[p.name] ?? "").trim();

      if (raw === "") continue;

      if (p.type === "int") {
        const n = parseInt(raw, 10);

        if (!Number.isFinite(n)) {
          onValidationError(action.name, `Invalid int for '${p.name}'`);

          return;
        }
        args[p.name] = n;
      } else if (p.type === "float") {
        const n = Number(raw);

        if (!Number.isFinite(n)) {
          onValidationError(action.name, `Invalid float for '${p.name}'`);

          return;
        }
        args[p.name] = n;
      } else if (p.type === "bool") {
        args[p.name] = raw === "true";
      } else {
        args[p.name] = raw;
      }
    }

    onRun(action.name, args);
  };

  return (
    <div className="action-card">
      <div className="action-head">
        <div className="row-flex">
          {action.category ? <span className="tag mono muted">{action.category}</span> : null}
          <strong className="mono">{action.name}</strong>
          <span className="small muted">{action.description}</span>
        </div>
        <button className="primary" onClick={handleRun}>
          Run
        </button>
      </div>

      {action.params.length > 0 ? (
        <div className="action-params">
          {action.params.map((p) => (
            <div key={p.name} className="action-field">
              <span className="xs muted mono">
                {p.name}
                {p.required ? "*" : ""}
              </span>
              {p.options && p.options.length > 0 ? (
                <select
                  className="mono"
                  value={values[p.name] ?? ""}
                  onChange={(e) => setValues((prev) => ({ ...prev, [p.name]: e.target.value }))}
                >
                  {!p.required ? <option value="">(default)</option> : null}
                  {p.options.map((o) => (
                    <option key={o} value={o}>
                      {o}
                    </option>
                  ))}
                </select>
              ) : p.type === "bool" ? (
                <select
                  className="mono"
                  value={values[p.name] ?? "true"}
                  onChange={(e) => setValues((prev) => ({ ...prev, [p.name]: e.target.value }))}
                >
                  <option value="true">true</option>
                  <option value="false">false</option>
                </select>
              ) : (
                <input
                  type="text"
                  className="mono"
                  style={{ width: 130 }}
                  placeholder={p.description || p.type}
                  value={values[p.name] ?? ""}
                  onChange={(e) => setValues((prev) => ({ ...prev, [p.name]: e.target.value }))}
                />
              )}
            </div>
          ))}
        </div>
      ) : null}

      {output ? <div className={`action-out mono ${output.ok ? "ok" : "err"}`}>{output.text}</div> : null}
    </div>
  );
}
