import { useCallback, useRef, useState } from "react";
import { deleteEnt, fetchEntDetail, mutateComponent } from "../api/endpoints";
import { shortCompField } from "../lib/format";
import type { BridgeEntDetail, EntHistoryEntry } from "../types/ents";
import { useAutoPoll } from "./useAutoPoll";
import { useCompFlash } from "./useCompFlash";
import { useDeleteArm } from "./useDeleteArm";
import { useInspectorViewState } from "./useInspectorViewState";

export interface EntInspectorController {
  readonly selectedEntId: string | null;
  readonly selectedEntScopeId: number | null;
  readonly entHistory: readonly EntHistoryEntry[];
  readonly entDetail: BridgeEntDetail | null;
  readonly inspRateMs: number;
  readonly compFilter: string;
  readonly collapsedGroups: ReadonlySet<string>;
  readonly openTrees: ReadonlySet<string>;
  readonly changedComps: ReadonlySet<string>;
  readonly deleteArmedKey: string;
  readonly setInspRateMs: (ms: number) => void;
  readonly setCompFilter: (value: string) => void;
  readonly selectEnt: (entId: string, pushHistory: boolean, scopeId: number | null) => void;
  readonly goBackEnt: () => void;
  readonly resetInspector: () => void;
  readonly refreshDetail: (isPoll?: boolean) => void;
  readonly toggleCompGroup: (groupName: string) => void;
  readonly setAllGroups: (collapse: boolean) => void;
  readonly setTreeOpen: (key: string, open: boolean) => void;
  readonly commitComponent: (
    compName: string,
    payload: Readonly<{ value?: unknown; unset?: boolean }>,
  ) => Promise<void>;
  readonly deleteSelected: (onDeleted: () => void) => Promise<void>;
}

export function useEntInspector(
  activeScopeId: number | null,
  pollingEnabled: boolean,
  showToast: (msg: string, ok: boolean) => void,
): EntInspectorController {
  const [selectedEntId, setSelectedEntId] = useState<string | null>(null);
  const [selectedEntScopeId, setSelectedEntScopeId] = useState<number | null>(null);
  const [entHistory, setEntHistory] = useState<readonly EntHistoryEntry[]>([]);
  const [entDetail, setEntDetail] = useState<BridgeEntDetail | null>(null);
  const [inspRateMs, setInspRateMs] = useState(200);

  const view = useInspectorViewState();
  const { changedComps, recordSnapshot, resetFlashes } = useCompFlash();
  const deleteArm = useDeleteArm();
  const busyRef = useRef(false);
  const selRef = useRef<{ scopeId: number | null; entId: string | null }>({ scopeId: null, entId: null });

  const effectiveScopeId = selectedEntScopeId ?? activeScopeId;
  selRef.current = { scopeId: effectiveScopeId, entId: selectedEntId };

  const fetchFor = useCallback(
    (scopeId: number | null, entId: string | null, isPoll: boolean) => {
      if (scopeId === null || !entId) {
        setEntDetail(null);
        resetFlashes();

        return;
      }

      if (isPoll && (busyRef.current || document.hidden)) return;

      busyRef.current = true;
      void fetchEntDetail(scopeId, entId)
        .then((res) => {
          busyRef.current = false;

          if (selRef.current.scopeId !== scopeId || selRef.current.entId !== entId) return;

          if (res.notFound) {
            setEntDetail((prev) => (prev ? { ...prev, alive: false } : null));

            return;
          }

          if (res.detail) {
            recordSnapshot(res.detail, isPoll);
            setEntDetail(res.detail);
          }
        })
        .catch(() => {
          busyRef.current = false;
        });
    },
    [recordSnapshot, resetFlashes],
  );

  const refreshDetail = useCallback(
    (isPoll = false) => {
      if (isPoll && entDetail?.alive === false) return;

      fetchFor(effectiveScopeId, selectedEntId, isPoll);
    },
    [effectiveScopeId, entDetail?.alive, fetchFor, selectedEntId],
  );

  useAutoPoll(
    pollingEnabled && selectedEntId !== null && effectiveScopeId !== null,
    inspRateMs,
    () => refreshDetail(true),
    true,
  );

  const selectEnt = useCallback(
    (entId: string, pushHistory: boolean, scopeId: number | null) => {
      const targetScope = scopeId ?? activeScopeId;

      if (pushHistory && selectedEntId && effectiveScopeId !== null) {
        if (selectedEntId !== entId || effectiveScopeId !== targetScope) {
          setEntHistory((prev) => [...prev, { scopeId: effectiveScopeId, entId: selectedEntId }]);
        }
      } else if (!pushHistory) {
        setEntHistory([]);
      }

      selRef.current = { scopeId: targetScope, entId };
      setSelectedEntScopeId(targetScope);
      setSelectedEntId(entId);
      setEntDetail(null);
      view.resetOpenTrees();
      resetFlashes();
      fetchFor(targetScope, entId, false);
    },
    [activeScopeId, effectiveScopeId, fetchFor, resetFlashes, selectedEntId, view],
  );

  const goBackEnt = useCallback(() => {
    const prev = entHistory[entHistory.length - 1];

    if (!prev) return;

    setEntHistory((list) => list.slice(0, -1));
    selRef.current = { scopeId: prev.scopeId, entId: prev.entId };
    setSelectedEntScopeId(prev.scopeId);
    setSelectedEntId(prev.entId);
    setEntDetail(null);
    view.resetOpenTrees();
    resetFlashes();
    fetchFor(prev.scopeId, prev.entId, false);
  }, [entHistory, fetchFor, resetFlashes, view]);

  const resetInspector = useCallback(() => {
    selRef.current = { scopeId: null, entId: null };
    setSelectedEntId(null);
    setSelectedEntScopeId(null);
    setEntHistory([]);
    setEntDetail(null);
    view.resetOpenTrees();
    deleteArm.disarm();
    resetFlashes();
  }, [deleteArm, resetFlashes, view]);

  const setAllGroups = useCallback((collapse: boolean) => view.setAllGroups(collapse, entDetail), [entDetail, view]);

  const commitComponent = useCallback(
    async (compName: string, payload: Readonly<{ value?: unknown; unset?: boolean }>) => {
      const scopeId = entDetail ? entDetail.scopeId : effectiveScopeId;
      const entId = entDetail ? entDetail.id : selectedEntId;

      if (scopeId === null || !entId) return;

      const res = await mutateComponent(scopeId, entId, compName, payload);

      if (res.ok && res.data) {
        recordSnapshot(res.data, false);
        setEntDetail(res.data);
        showToast(payload.unset ? `Unset ${shortCompField(compName)}` : `Updated ${shortCompField(compName)}`, true);
      } else {
        showToast(`Edit failed: ${res.error ?? "unknown error"}`, false);
        fetchFor(scopeId, entId, false);
      }
    },
    [effectiveScopeId, entDetail, fetchFor, recordSnapshot, selectedEntId, showToast],
  );

  const deleteSelected = useCallback(
    async (onDeleted: () => void) => {
      if (!entDetail || !entDetail.alive) return;
      if (!deleteArm.armOrConfirm(`${entDetail.scopeId}:${entDetail.id}`)) return;

      const res = await deleteEnt(entDetail.scopeId, entDetail.id);

      if (res.ok) {
        showToast(`Disposed ${entDetail.id}`, true);
        setEntDetail((prev) => (prev ? { ...prev, alive: false } : null));
        onDeleted();
      } else {
        showToast(`Delete failed: ${res.error ?? "unknown error"}`, false);
      }
    },
    [deleteArm, entDetail, showToast],
  );

  return {
    selectedEntId,
    selectedEntScopeId,
    entHistory,
    entDetail,
    inspRateMs,
    compFilter: view.compFilter,
    collapsedGroups: view.collapsedGroups,
    openTrees: view.openTrees,
    changedComps,
    deleteArmedKey: deleteArm.armedKey,
    setInspRateMs,
    setCompFilter: view.setCompFilter,
    selectEnt,
    goBackEnt,
    resetInspector,
    refreshDetail,
    toggleCompGroup: view.toggleCompGroup,
    setAllGroups,
    setTreeOpen: view.setTreeOpen,
    commitComponent,
    deleteSelected,
  };
}
