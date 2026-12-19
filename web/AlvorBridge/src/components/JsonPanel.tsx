import { useState } from "react";
import type { JsonKind } from "../types/session";

const SCOPE_JSON_TABS: readonly (readonly [JsonKind, string])[] = [
  ["entDetail", "Ent Detail"],
  ["ents", "Ents"],
  ["spatial", "Spatial"],
  ["gpu", "GPU"],
  ["section", "Section"],
  ["services", "Services"],
];

const PROCESS_JSON_TABS: readonly (readonly [JsonKind, string])[] = [
  ["scopes", "Scopes"],
  ["ui", "UI"],
  ["perf", "Perf"],
  ["patch", "Patch"],
  ["heartbeat", "Heartbeat"],
  ["actions", "Actions"],
  ["clock", "Clock"],
  ["logs", "Logs"],
  ["timeline", "Events"],
];

export interface JsonPanelProps {
  readonly jsonKind: JsonKind;
  readonly endpoint: string;
  readonly jsonText: string;
  readonly onSelectKind: (kind: JsonKind) => void;
}

export function JsonPanel({ jsonKind, endpoint, jsonText, onSelectKind }: JsonPanelProps) {
  const [copied, setCopied] = useState(false);

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(jsonText);
    } catch {
      // Clipboard write may fail when document is unfocused.
    }
    setCopied(true);
    window.setTimeout(() => setCopied(false), 1000);
  };

  return (
    <section className="json-deck">
      <div className="pane-head" style={{ flexWrap: "wrap", gap: 8 }}>
        <div className="row-flex" style={{ flexWrap: "wrap", gap: 8 }}>
          <span className="json-group-label">Scope</span>
          <div className="seg">
            {SCOPE_JSON_TABS.map(([kind, label]) => (
              <button
                key={kind}
                className={jsonKind === kind ? "active" : undefined}
                onClick={() => onSelectKind(kind)}
              >
                {label}
              </button>
            ))}
          </div>
          <span className="json-group-label">Process</span>
          <div className="seg">
            {PROCESS_JSON_TABS.map(([kind, label]) => (
              <button
                key={kind}
                className={jsonKind === kind ? "active" : undefined}
                onClick={() => onSelectKind(kind)}
              >
                {label}
              </button>
            ))}
          </div>
          <span className="mono small muted">{endpoint}</span>
        </div>
        <button onClick={() => void handleCopy()}>{copied ? "Copied" : "Copy JSON"}</button>
      </div>
      <pre className="json-pre mono">{jsonText}</pre>
    </section>
  );
}
