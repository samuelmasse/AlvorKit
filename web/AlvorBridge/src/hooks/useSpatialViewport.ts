import { useCallback, useRef, useState } from "react";
import { fetchSpatial } from "../api/endpoints";
import { focusSpatialOnEnt, syncFreeCamToPlayer } from "../lib/spatialTypes";
import type {
  BridgeSpatialSnapshot,
  FreeCamState,
  SpatialController,
  SpatialMode,
  TopCamState,
} from "../types/spatial";
import { useAutoPoll } from "./useAutoPoll";
import { useFrameCapture } from "./useFrameCapture";

export type { SpatialController };

export function useSpatialViewport(selectedScopeId: number | null, active: boolean): SpatialController {
  const [spatialData, setSpatialData] = useState<BridgeSpatialSnapshot | null>(null);
  const [mode, setModeState] = useState<SpatialMode>("pov");
  const [showFrame, setShowFrameState] = useState(false);
  const [frameWidth, setFrameWidthState] = useState(1280);
  const [frameOpacity, setFrameOpacity] = useState(1.0);
  const [showLinks, setShowLinks] = useState(true);
  const [showProps, setShowPropsState] = useState(false);
  const [hiddenCats, setHiddenCats] = useState<ReadonlySet<string>>(() => new Set());
  const [rateMs, setRateMs] = useState(200);

  const freeCamRef = useRef<FreeCamState>({ initialized: false, pos: [0, 0, 0], yaw: 0, pitch: -0.2, speed: 8 });
  const topCamRef = useRef<TopCamState>({ panX: 0, panY: 0, scale: 9 });
  const frame = useFrameCapture();
  const fetchBusyRef = useRef(false);
  const scopeRef = useRef<number | null>(selectedScopeId);
  const spatialRef = useRef<BridgeSpatialSnapshot | null>(null);
  const propsRef = useRef(showProps);

  scopeRef.current = selectedScopeId;
  spatialRef.current = spatialData;
  propsRef.current = showProps;

  const refreshFrame = useCallback(
    (overrideWidth?: number) => {
      const id = scopeRef.current;

      if (id === null || !spatialRef.current?.hasFrameCapture) return;

      frame.loadFrame(id, overrideWidth ?? frameWidth, () => scopeRef.current === id);
    },
    [frame, frameWidth],
  );

  const refreshSpatial = useCallback((overrideProps?: boolean) => {
    const id = scopeRef.current;

    if (id === null || fetchBusyRef.current) return;

    const includeProps = overrideProps ?? propsRef.current;
    fetchBusyRef.current = true;

    void fetchSpatial(id, includeProps).then((data) => {
      fetchBusyRef.current = false;

      if (scopeRef.current !== id) return;

      const hadCam = Boolean(spatialRef.current?.hasCamera);
      spatialRef.current = data;
      setSpatialData(data);

      if (data?.hasCamera && data.camera && (!freeCamRef.current.initialized || !hadCam)) {
        syncFreeCamToPlayer(data.camera, freeCamRef.current, topCamRef.current, true);

        if (data.ents.length === 0 && data.totalCount > 0 && !includeProps) {
          propsRef.current = true;
          setShowPropsState(true);
          refreshSpatial(true);
        }
      }
    });
  }, []);

  useAutoPoll(
    active && selectedScopeId !== null,
    rateMs,
    () => {
      refreshSpatial();
      if (showFrame && mode === "pov") refreshFrame();
    },
    true,
  );

  const setMode = useCallback(
    (next: SpatialMode) => {
      setModeState(next);

      if (next === "freecam" && !freeCamRef.current.initialized && spatialRef.current?.camera) {
        syncFreeCamToPlayer(spatialRef.current.camera, freeCamRef.current, topCamRef.current, true);
      }

      if (next === "pov" && showFrame) refreshFrame();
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
      if (showFrame) refreshFrame(width);
    },
    [refreshFrame, showFrame],
  );

  const setShowProps = useCallback(
    (next: boolean) => {
      propsRef.current = next;
      setShowPropsState(next);

      if (next) {
        setHiddenCats((prev) => {
          if (!prev.has("prop")) return prev;

          const updated = new Set(prev);
          updated.delete("prop");

          return updated;
        });
      }

      refreshSpatial(next);
    },
    [refreshSpatial],
  );

  const toggleCategory = useCallback(
    (cat: string) => {
      if (cat === "prop") {
        setShowProps(!propsRef.current);

        return;
      }

      setHiddenCats((prev) => {
        const next = new Set(prev);
        if (next.has(cat)) next.delete(cat);
        else next.add(cat);

        return next;
      });
    },
    [setShowProps],
  );

  const focusEnt = useCallback(
    (entId: string | null) => {
      if (!entId || !spatialRef.current) return;

      if (focusSpatialOnEnt(spatialRef.current, entId, freeCamRef.current) && mode === "pov") {
        setModeState("freecam");
      }
    },
    [mode],
  );

  const resetCamera = useCallback(
    (offsetBack?: boolean) => {
      if (!spatialRef.current?.camera) return;

      syncFreeCamToPlayer(
        spatialRef.current.camera,
        freeCamRef.current,
        topCamRef.current,
        offsetBack ?? mode === "freecam",
      );
    },
    [mode],
  );

  const locateEnt = useCallback(
    (entId: string) => {
      if (spatialRef.current?.hasCamera) {
        focusEnt(entId);

        return;
      }

      const id = scopeRef.current;

      if (id === null) return;

      void fetchSpatial(id, true).then((data) => {
        if (!data || scopeRef.current !== id) return;

        spatialRef.current = data;
        setSpatialData(data);
        if (focusSpatialOnEnt(data, entId, freeCamRef.current)) setModeState("freecam");
      });
    },
    [focusEnt],
  );

  const resetSpatial = useCallback(() => {
    spatialRef.current = null;
    setSpatialData(null);
    freeCamRef.current.initialized = false;
    frame.resetFrame();
  }, [frame]);

  return {
    spatialData,
    mode,
    showFrame,
    frameWidth,
    frameOpacity,
    showLinks,
    showProps,
    hiddenCats,
    rateMs,
    freeCamRef,
    topCamRef,
    frameImgRef: frame.frameImgRef,
    frameReadyRef: frame.frameReadyRef,
    setMode,
    setShowFrame,
    setFrameWidth,
    setFrameOpacity,
    setShowLinks,
    setShowProps,
    toggleCategory,
    setRateMs,
    refreshSpatial,
    refreshFrame,
    focusEnt,
    resetCamera,
    locateEnt,
    resetSpatial,
  };
}
