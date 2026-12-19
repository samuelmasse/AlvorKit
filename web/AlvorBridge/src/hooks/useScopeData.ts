import { useCallback, useRef, useState } from "react";
import { fetchGpu, fetchScopeEnts, fetchScopeServices, fetchSection } from "../api/endpoints";
import type { EntsQueryParams } from "../api/http";
import type { BridgeScopeEnts } from "../types/ents";
import type { BridgeScopeServices } from "../types/session";
import type { BridgeGpuSnapshot, BridgeSectionData } from "../types/telemetry";
import { useAutoPoll } from "./useAutoPoll";
import { useScopeDiff, type ScopeDiffController } from "./useScopeDiff";

export const ENT_PAGE_LIMIT = 100;

export const INITIAL_ENT_QUERY: EntsQueryParams = {
  arena: "",
  bag: "",
  category: "",
  has: "",
  search: "",
  sort: "relevance",
  offset: 0,
  limit: ENT_PAGE_LIMIT,
};

export interface ScopeDataController extends ScopeDiffController {
  readonly scopeServices: BridgeScopeServices | null;
  readonly scopeEnts: BridgeScopeEnts | null;
  readonly entFetchError: string;
  readonly entQuery: EntsQueryParams;
  readonly entRateMs: number;
  readonly gpuData: BridgeGpuSnapshot | null;
  readonly sectionData: BridgeSectionData | null;
  readonly activeSectionName: string;
  readonly sectionSearch: string;
  readonly setEntRateMs: (ms: number) => void;
  readonly setSectionSearch: (val: string) => void;
  readonly updateEntQuery: (
    patch: Partial<Omit<EntsQueryParams, "limit">>,
    scopeId: number | null,
    autoSelect?: boolean,
  ) => void;
  readonly refreshServices: (scopeId: number | null) => void;
  readonly refreshEnts: (
    scopeId: number | null,
    autoSelect: boolean,
    isPoll: boolean,
    queryOverride?: EntsQueryParams,
  ) => void;
  readonly refreshGpu: (scopeId: number | null) => void;
  readonly selectSection: (scopeId: number | null, name: string) => void;
  readonly refreshSection: (scopeId: number | null, name?: string) => void;
  readonly resetScopeData: (keepEntsQuery?: boolean) => void;
}

export function useScopeData(
  selectedScopeId: number | null,
  pollEnts: boolean,
  pollSections: boolean,
  onUpdateNodeEntCount: (scopeId: number, totalLive: number) => void,
  onAutoSelectEnt: (scopeId: number, entId: string) => void,
  showToast: (msg: string, ok: boolean) => void,
): ScopeDataController {
  const [scopeServices, setScopeServices] = useState<BridgeScopeServices | null>(null);
  const [scopeEnts, setScopeEnts] = useState<BridgeScopeEnts | null>(null);
  const [entFetchError, setEntFetchError] = useState("");
  const [entQuery, setEntQuery] = useState<EntsQueryParams>(INITIAL_ENT_QUERY);
  const [entRateMs, setEntRateMs] = useState(1000);
  const [gpuData, setGpuData] = useState<BridgeGpuSnapshot | null>(null);
  const [sectionData, setSectionData] = useState<BridgeSectionData | null>(null);
  const [activeSectionName, setActiveSectionName] = useState("");
  const [sectionSearch, setSectionSearch] = useState("");

  const diff = useScopeDiff(showToast);
  const scopeRef = useRef<number | null>(selectedScopeId);
  const entBusyRef = useRef(false);
  const queryRef = useRef<EntsQueryParams>(entQuery);
  const sectionNameRef = useRef(activeSectionName);

  scopeRef.current = selectedScopeId;
  queryRef.current = entQuery;
  sectionNameRef.current = activeSectionName;

  const refreshServices = useCallback((scopeId: number | null) => {
    if (scopeId === null) {
      setScopeServices(null);

      return;
    }

    void fetchScopeServices(scopeId).then((data) => {
      if (scopeRef.current === scopeId) setScopeServices(data);
    });
  }, []);

  const refreshEnts = useCallback(
    (scopeId: number | null, autoSelect: boolean, isPoll: boolean, queryOverride?: EntsQueryParams) => {
      if (scopeId === null) {
        setScopeEnts(null);

        return;
      }

      if (isPoll && (entBusyRef.current || document.hidden)) return;

      entBusyRef.current = true;
      const q = queryOverride ?? queryRef.current;

      void fetchScopeEnts(scopeId, q)
        .then((data) => {
          entBusyRef.current = false;

          if (scopeRef.current !== scopeId) return;

          setEntFetchError("");
          setScopeEnts(data);
          onUpdateNodeEntCount(scopeId, data.totalLive);

          if (data.sections.length > 0 && !data.sections.some((s) => s.name === sectionNameRef.current)) {
            const first = data.sections[0]?.name ?? "";
            sectionNameRef.current = first;
            setActiveSectionName(first);
          }

          if (autoSelect && data.ents.length > 0) {
            const firstId = data.playerEntId ?? data.ents[0]?.id;

            if (firstId) onAutoSelectEnt(scopeId, firstId);
          }
        })
        .catch((err: unknown) => {
          entBusyRef.current = false;

          if (scopeRef.current !== scopeId) return;

          setEntFetchError(err instanceof Error ? err.message : String(err));
        });
    },
    [onAutoSelectEnt, onUpdateNodeEntCount],
  );

  const updateEntQuery = useCallback(
    (patch: Partial<Omit<EntsQueryParams, "limit">>, scopeId: number | null, autoSelect = false) => {
      const next: EntsQueryParams = { ...queryRef.current, ...patch, limit: ENT_PAGE_LIMIT };
      queryRef.current = next;
      setEntQuery(next);
      refreshEnts(scopeId, autoSelect, false, next);
    },
    [refreshEnts],
  );

  const refreshGpu = useCallback((scopeId: number | null) => {
    if (scopeId === null) {
      setGpuData(null);

      return;
    }

    void fetchGpu(scopeId).then((data) => {
      if (scopeRef.current === scopeId) setGpuData(data);
    });
  }, []);

  const refreshSection = useCallback((scopeId: number | null, name?: string) => {
    const targetName = name ?? sectionNameRef.current;

    if (scopeId === null || !targetName) {
      setSectionData(null);

      return;
    }

    void fetchSection(scopeId, targetName).then((data) => {
      if (scopeRef.current === scopeId && sectionNameRef.current === targetName) setSectionData(data);
    });
  }, []);

  const selectSection = useCallback(
    (scopeId: number | null, name: string) => {
      sectionNameRef.current = name;
      setActiveSectionName(name);
      setSectionData(null);
      refreshSection(scopeId, name);
    },
    [refreshSection],
  );

  const resetScopeData = useCallback(
    (keepEntsQuery = false) => {
      setScopeEnts(null);
      setEntFetchError("");
      setGpuData(null);
      setSectionData(null);
      sectionNameRef.current = "";
      setActiveSectionName("");
      diff.resetDiff();

      if (!keepEntsQuery) {
        const next: EntsQueryParams = { ...INITIAL_ENT_QUERY, sort: queryRef.current.sort };
        queryRef.current = next;
        setEntQuery(next);
      }
    },
    [diff],
  );

  useAutoPoll(
    pollEnts && selectedScopeId !== null,
    entRateMs,
    () => {
      refreshEnts(scopeRef.current, false, true);
    },
    true,
  );

  useAutoPoll(
    pollSections && selectedScopeId !== null && Boolean(activeSectionName),
    1000,
    () => {
      refreshSection(scopeRef.current);
    },
    false,
  );

  return {
    ...diff,
    scopeServices,
    scopeEnts,
    entFetchError,
    entQuery,
    entRateMs,
    gpuData,
    sectionData,
    activeSectionName,
    sectionSearch,
    setEntRateMs,
    setSectionSearch,
    updateEntQuery,
    refreshServices,
    refreshEnts,
    refreshGpu,
    selectSection,
    refreshSection,
    resetScopeData,
  };
}
