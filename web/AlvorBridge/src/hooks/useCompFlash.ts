import { useCallback, useEffect, useRef, useState } from "react";
import { compSig } from "../lib/format";
import type { BridgeEntDetail } from "../types/ents";

export interface CompFlashState {
  readonly changedComps: ReadonlySet<string>;
  readonly recordSnapshot: (next: BridgeEntDetail, isPoll: boolean) => void;
  readonly resetFlashes: () => void;
}

export function useCompFlash(): CompFlashState {
  const [changedComps, setChangedComps] = useState<ReadonlySet<string>>(() => new Set());
  const prevSigsRef = useRef<Map<string, string>>(new Map());
  const timersRef = useRef<Map<string, number>>(new Map());

  const resetFlashes = useCallback(() => {
    for (const id of timersRef.current.values()) window.clearTimeout(id);
    timersRef.current.clear();
    prevSigsRef.current.clear();
    setChangedComps(new Set());
  }, []);

  useEffect(() => resetFlashes, [resetFlashes]);

  const recordSnapshot = useCallback((next: BridgeEntDetail, isPoll: boolean) => {
    const nextSigs = new Map<string, string>();

    for (const c of next.components) nextSigs.set(c.name, compSig(c));

    if (isPoll && prevSigsRef.current.size > 0) {
      const newlyChanged: string[] = [];

      for (const [name, sig] of nextSigs.entries()) {
        const prev = prevSigsRef.current.get(name);

        if (prev !== undefined && prev !== sig) newlyChanged.push(name);
      }

      if (newlyChanged.length > 0) {
        setChangedComps((prev) => {
          const updated = new Set(prev);
          for (const name of newlyChanged) updated.add(name);

          return updated;
        });

        for (const name of newlyChanged) {
          const existing = timersRef.current.get(name);

          if (existing !== undefined) window.clearTimeout(existing);

          const tid = window.setTimeout(() => {
            timersRef.current.delete(name);
            setChangedComps((prev) => {
              if (!prev.has(name)) return prev;

              const updated = new Set(prev);
              updated.delete(name);

              return updated;
            });
          }, 260);
          timersRef.current.set(name, tid);
        }
      }
    }

    prevSigsRef.current = nextSigs;
  }, []);

  return { changedComps, recordSnapshot, resetFlashes };
}
