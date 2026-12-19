import type { BridgePerfSample } from "../types/telemetry";

export function drawPerfChart(canvas: HTMLCanvasElement, samples: readonly BridgePerfSample[]): void {
  const rect = canvas.getBoundingClientRect();
  const dpr = Math.min(2, window.devicePixelRatio || 1);
  const w = Math.max(1, Math.floor(rect.width));
  const h = Math.max(1, Math.floor(rect.height));
  canvas.width = Math.floor(w * dpr);
  canvas.height = Math.floor(h * dpr);

  const ctx = canvas.getContext("2d");

  if (!ctx) return;

  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.fillStyle = "#090d14";
  ctx.fillRect(0, 0, w, h);

  if (samples.length === 0) return;

  let maxMs = 34;

  for (const s of samples) {
    if (s.frameMs > maxMs) maxMs = s.frameMs;
  }

  maxMs = Math.min(200, Math.ceil(maxMs / 10) * 10);

  for (const ref of [16.67, 33.33]) {
    if (ref > maxMs) continue;

    const y = h - (ref / maxMs) * (h - 14) - 4;
    ctx.strokeStyle = ref < 20 ? "rgba(63,185,80,0.35)" : "rgba(210,153,34,0.35)";
    ctx.setLineDash([4, 4]);
    ctx.beginPath();
    ctx.moveTo(0, y);
    ctx.lineTo(w, y);
    ctx.stroke();
    ctx.setLineDash([]);
    ctx.fillStyle = "rgba(139,148,158,0.8)";
    ctx.font = "10px ui-monospace, Consolas, monospace";
    ctx.fillText(`${ref.toFixed(1)}ms`, 4, y - 3);
  }

  const barW = Math.max(1.5, w / Math.max(60, samples.length));
  const startX = w - samples.length * barW;

  for (let i = 0; i < samples.length; i++) {
    const s = samples[i];

    if (!s) continue;

    const bh = Math.min(h - 8, (s.frameMs / maxMs) * (h - 14));
    const x = startX + i * barW;
    ctx.fillStyle = s.frameMs > 33.3 ? "#f85149" : s.frameMs > 16.7 ? "#d29922" : "#58a6ff";
    ctx.fillRect(x, h - bh - 4, Math.max(1, barW - 0.6), bh);

    if (s.gen0 > 0 || s.gen1 > 0 || s.gen2 > 0) {
      ctx.fillStyle = s.gen2 > 0 ? "#ff6b6b" : "#bc8cff";
      ctx.fillRect(x, 2, Math.max(2, barW), 4);
    }
  }
}
