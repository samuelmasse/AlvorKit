import { useCallback, useRef, useState, type MutableRefObject } from "react";
import { fetchUi } from "../api/endpoints";
import { collectCollapsibleUiIds, findUiNodeById } from "../lib/uiHelpers";
import type { BridgeUiSnapshot, UiLayoutMode } from "../types/ui";
import { useAutoPoll } from "./useAutoPoll";
import { useFrameCapture } from "./useFrameCapture";

export interface UiDebuggerController {
  readonly uiData: BridgeUiSnapshot | null;
  readonly layout: UiLayoutMode;
  readonly showFrame: boolean;
  readonly frameWidth: number;
  readonly frameOpacity: number;
  readonly showBoxes: boolean;
  readonly showBoxModel: boolean;
  readonly hideEmpty: boolean;
  readonly surfaceFilter: number;
  readonly treeSearch: string;
  readonly collapsedNodes: ReadonlySet<string>;
  readonly hoveredId: string | null;
  readonly rateMs: number;
  readonly frameImgRef: MutableRefObject<HTMLImageElement | null>;
  readonly frameReadyRef: MutableRefObject<boolean>;
  readonly setLayout: (next: UiLayoutMode) => void;
  readonly setShowFrame: (next: boolean) => void;
  readonly setFrameWidth: (width: number) => void;
  readonly setFrameOpacity: (opacity: number) => void;
  readonly setShowBoxes: (next: boolean) => void;
  readonly setShowBoxModel: (next: boolean) => void;
  readonly setHideEmpty: (next: boolean) => void;
  readonly setSurfaceFilter: (index: number) => void;
  readonly setTreeSearch: (value: string) => void;
  readonly setHoveredId: (id: string | null) => void;
  readonly setRateMs: (ms: number) => void;
  readonly refreshUi: (scopeId?: number | null, isPoll?: boolean) => void;
  readonly refreshFrame: (scopeId?: number | null, overrideWidth?: number) => void;
  readonly toggleCollapse: (id: string) => void;
  readonly expandAll: () => void;
  readonly collapseAll: () => void;
  readonly expandAncestorsOf: (entId: string) => void;
  readonly resetUi: () => void;
}

export function useUiDebugger(targetScopeId: number | null, active: boolean): UiDebuggerController {
  const [uiData, setUiData] = useState<BridgeUiSnapshot | null>(null);
  const [layout, setLayoutState] = useState<UiLayoutMode>("split");
  const [showFrame, setShowFrameState] = useState(true);
  const [frameWidth, setFrameWidthState] = useState(1280);
  const [frameOpacity, setFrameOpacity] = useState(0.85);
  const [showBoxes, setShowBoxes] = useState(true);
  const [showBoxModel, setShowBoxModel] = useState(true);
  const [hideEmpty, setHideEmpty] = useState(true);
  const [surfaceFilter, setSurfaceFilter] = useState(-1);
  const [treeSearch, setTreeSearch] = useState("");
  const [collapsedNodes, setCollapsedNodes] = useState<ReadonlySet<string>>(() => new Set());
  const [hoveredId, setHoveredId] = useState<string | null>(null);
  const [rateMs, setRateMs] = useState(200);

  const frame = useFrameCapture();
  const fetchBusyRef = useRef(false);
  const targetRef = useRef<number | null>(targetScopeId);
  const uiDataRef = useRef<BridgeUiSnapshot | null>(null);

  targetRef.current = targetScopeId;
  uiDataRef.current = uiData;

  const refreshFrame = useCallback(
    (explicitScopeId?: number | null, overrideWidth?: number) => {
      const id = explicitScopeId !== undefined ? explicitScopeId : targetRef.current;

      if (id === null || !uiDataRef.current?.hasFrameCapture) return;

      frame.loadFrame(id, overrideWidth ?? frameWidth, () => true);
    },
    [frame, frameWidth],
  );

  const refreshUi = useCallback((explicitScopeId?: number | null, isPoll = false) => {
    const id = explicitScopeId !== undefined ? explicitScopeId : targetRef.current;

    if (id === null) {
      uiDataRef.current = null;
      setUiData(null);

      return;
    }

    if (isPoll && (fetchBusyRef.current || document.hidden)) return;

    fetchBusyRef.current = true;
    void fetchUi(id).then((data) => {
      fetchBusyRef.current = false;
      uiDataRef.current = data;
      setUiData(data);

      if (data) {
        setSurfaceFilter((cur) => (cur >= 0 && !data.surfaces.some((s) => s.index === cur) ? -1 : cur));
      }
    });
  }, []);

  useAutoPoll(
    active && targetScopeId !== null,
    rateMs,
    () => {
      refreshUi(undefined, true);
      if (showFrame && layout !== "tree") refreshFrame();
    },
    true,
  );

  const setLayout = useCallback(
    (next: UiLayoutMode) => {
      setLayoutState(next);
      if (next !== "tree" && showFrame) refreshFrame();
    },
    [refreshFrame, showFrame],
  );

  const setShowFrame = useCallback(
    (next: boolean) => {
      setShowFrameState(next);
      if (next) refreshFrame();
    },
    [refreshFrame],
  );

  const setFrameWidth = useCallback(
    (width: number) => {
      setFrameWidthState(width);
      if (showFrame) refreshFrame(undefined, width);
    },
    [refreshFrame, showFrame],
  );

  const toggleCollapse = useCallback((id: string) => {
    setCollapsedNodes((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);

      return next;
    });
  }, []);

  const expandAll = useCallback(() => setCollapsedNodes(new Set()), []);
  const collapseAll = useCallback(() => setCollapsedNodes(collectCollapsibleUiIds(uiDataRef.current)), []);

  const expandAncestorsOf = useCallback((entId: string) => {
    const match = findUiNodeById(uiDataRef.current, entId);

    if (!match) return;

    const byId = new Map(match.surface.nodes.map((n) => [n.id, n]));
    const ancestors: string[] = [];
    let cur = match.node.parentId;

    while (cur) {
      ancestors.push(cur);
      cur = byId.get(cur)?.parentId ?? null;
    }

    if (ancestors.length === 0) return;

    setCollapsedNodes((prev) => {
      if (!ancestors.some((a) => prev.has(a))) return prev;

      const next = new Set(prev);
      for (const a of ancestors) next.delete(a);

      return next;
    });
  }, []);

  const resetUi = useCallback(() => {
    uiDataRef.current = null;
    setUiData(null);
    setHoveredId(null);
    frame.resetFrame();
  }, [frame]);

  return {
    uiData,
    layout,
    showFrame,
    frameWidth,
    frameOpacity,
    showBoxes,
    showBoxModel,
    hideEmpty,
    surfaceFilter,
    treeSearch,
    collapsedNodes,
    hoveredId,
    rateMs,
    frameImgRef: frame.frameImgRef,
    frameReadyRef: frame.frameReadyRef,
    setLayout,
    setShowFrame,
    setFrameWidth,
    setFrameOpacity,
    setShowBoxes,
    setShowBoxModel,
    setHideEmpty,
    setSurfaceFilter,
    setTreeSearch,
    setHoveredId,
    setRateMs,
    refreshUi,
    refreshFrame,
    toggleCollapse,
    expandAll,
    collapseAll,
    expandAncestorsOf,
    resetUi,
  };
}
