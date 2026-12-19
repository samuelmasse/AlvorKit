import type { BridgeClockCommand, BridgeClockState } from "../types/telemetry";

const SCALE_OPTIONS = ["0.1", "0.25", "0.5", "1", "2", "4"];

export interface ClockBarProps {
  readonly visible: boolean;
  readonly clockState: BridgeClockState | null;
  readonly onApply: (cmd: BridgeClockCommand) => void;
}

export function ClockBar({ visible, clockState, onApply }: ClockBarProps) {
  if (!visible || !clockState || !clockState.available) return null;

  const targetScale = String(Number(clockState.timeScale.toFixed(2)));
  const selectedScale = SCALE_OPTIONS.includes(targetScale) ? targetScale : "1";

  return (
    <div className="clock-bar">
      <button
        className={clockState.paused ? "paused" : undefined}
        title="Pause / Resume simulation clock"
        onClick={() => onApply({ paused: !clockState.paused })}
      >
        {clockState.paused ? "▶ Resume" : "⏸ Pause"}
      </button>
      <button title="Step 1 simulation tick" onClick={() => onApply({ stepTicks: 1 })}>
        +1t
      </button>
      <button title="Step 10 simulation ticks" onClick={() => onApply({ stepTicks: 10 })}>
        +10t
      </button>
      <select
        className="mono"
        title="Simulation time scale"
        value={selectedScale}
        onChange={(e) => onApply({ timeScale: Number(e.target.value) })}
      >
        {SCALE_OPTIONS.map((opt) => (
          <option key={opt} value={opt}>
            {opt}x
          </option>
        ))}
      </select>
      <span className="mono xs muted">t:{clockState.tickCount}</span>
    </div>
  );
}
