import { useCallback, useState } from "react";
import { captureSnapshot, runDiff } from "../api/endpoints";
import type { BridgeDiffResult, BridgeDiffSnapshotInfo } from "../types/patchDiff";

export interface ScopeDiffController {
  readonly scopeSnapshots: ReadonlyMap<number, BridgeDiffSnapshotInfo>;
  readonly activeDiff: BridgeDiffResult | null;
  readonly diffOpen: boolean;
  readonly setDiffOpen: (open: boolean) => void;
  readonly captureScopeSnapshot: (scopeId: number | null, entId: string | null) => Promise<void>;
  readonly runScopeDiff: (scopeId: number | null, snapshotId: string | null) => Promise<void>;
  readonly resetDiff: () => void;
}

export function useScopeDiff(showToast: (msg: string, ok: boolean) => void): ScopeDiffController {
  const [scopeSnapshots, setScopeSnapshots] = useState<ReadonlyMap<number, BridgeDiffSnapshotInfo>>(() => new Map());
  const [activeDiff, setActiveDiff] = useState<BridgeDiffResult | null>(null);
  const [diffOpen, setDiffOpen] = useState(false);

  const captureScopeSnapshot = useCallback(
    async (scopeId: number | null, entId: string | null) => {
      if (scopeId === null) return;

      const res = await captureSnapshot(scopeId, entId);

      if (res.ok && res.data) {
        const snap = res.data;
        setScopeSnapshots((prev) => {
          const next = new Map(prev);
          next.set(scopeId, snap);

          return next;
        });
        showToast(`Captured ${snap.snapshotId} (${snap.entCount} ent${snap.entCount === 1 ? "" : "s"})`, true);
      } else {
        showToast(`Snapshot failed: ${res.error ?? "unknown error"}`, false);
      }
    },
    [showToast],
  );

  const runScopeDiff = useCallback(
    async (scopeId: number | null, snapshotId: string | null) => {
      if (scopeId === null) return;

      const res = await runDiff(scopeId, snapshotId);

      if (res.ok && res.data) {
        setActiveDiff(res.data);
        setDiffOpen(true);
      } else {
        showToast(`Diff failed: ${res.error ?? "unknown error"}`, false);
      }
    },
    [showToast],
  );

  const resetDiff = useCallback(() => {
    setDiffOpen(false);
    setActiveDiff(null);
  }, []);

  return { scopeSnapshots, activeDiff, diffOpen, setDiffOpen, captureScopeSnapshot, runScopeDiff, resetDiff };
}
