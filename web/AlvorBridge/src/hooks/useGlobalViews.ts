import { useCallback, useRef, useState } from "react";
import { fetchActions, fetchPerf, invokeAction } from "../api/endpoints";
import type { ActionOutputEntry, BridgeActionInfo, BridgePerfSnapshot } from "../types/telemetry";
import { useAutoPoll } from "./useAutoPoll";

export interface GlobalViewsController {
  readonly actionsList: readonly BridgeActionInfo[] | null;
  readonly actionSearch: string;
  readonly actionOutputs: ReadonlyMap<string, ActionOutputEntry>;
  readonly perfData: BridgePerfSnapshot | null;
  readonly perfRateMs: number;
  readonly setActionSearch: (val: string) => void;
  readonly setPerfRateMs: (ms: number) => void;
  readonly refreshActions: () => void;
  readonly refreshPerf: (isPoll?: boolean) => void;
  readonly runAction: (name: string, args: Readonly<Record<string, unknown>>, onAfter?: () => void) => Promise<void>;
  readonly setActionError: (name: string, message: string) => void;
}

export function useGlobalViews(perfActive: boolean): GlobalViewsController {
  const [actionsList, setActionsList] = useState<readonly BridgeActionInfo[] | null>(null);
  const [actionSearch, setActionSearch] = useState("");
  const [actionOutputs, setActionOutputs] = useState<ReadonlyMap<string, ActionOutputEntry>>(() => new Map());
  const [perfData, setPerfData] = useState<BridgePerfSnapshot | null>(null);
  const [perfRateMs, setPerfRateMs] = useState(500);

  const perfBusyRef = useRef(false);

  const refreshActions = useCallback(() => {
    void fetchActions().then((list) => {
      if (list) setActionsList(list);
    });
  }, []);

  const refreshPerf = useCallback((isPoll = false) => {
    if (isPoll && (perfBusyRef.current || document.hidden)) return;

    perfBusyRef.current = true;
    void fetchPerf().then((data) => {
      perfBusyRef.current = false;
      if (data) setPerfData(data);
    });
  }, []);

  useAutoPoll(
    perfActive,
    perfRateMs,
    () => {
      refreshPerf(true);
    },
    false,
  );

  const setActionError = useCallback((name: string, message: string) => {
    setActionOutputs((prev) => {
      const next = new Map(prev);
      next.set(name, { ok: false, text: message });

      return next;
    });
  }, []);

  const runAction = useCallback(async (name: string, args: Readonly<Record<string, unknown>>, onAfter?: () => void) => {
    const res = await invokeAction(name, args);
    const msg = res.data?.message || res.error || (res.ok ? "OK" : "Failed");
    const extra = res.data?.data ? `\n${JSON.stringify(res.data.data, null, 2)}` : "";
    const ok = Boolean(res.ok && (!res.data || res.data.ok !== false));

    setActionOutputs((prev) => {
      const next = new Map(prev);
      next.set(name, { ok, text: msg + extra });

      return next;
    });
    onAfter?.();
  }, []);

  return {
    actionsList,
    actionSearch,
    actionOutputs,
    perfData,
    perfRateMs,
    setActionSearch,
    setPerfRateMs,
    refreshActions,
    refreshPerf,
    runAction,
    setActionError,
  };
}
