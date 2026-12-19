import { useCallback, useRef, type MutableRefObject } from "react";
import { frameImageUrl } from "../api/endpoints";

export interface FrameCaptureHandle {
  readonly frameImgRef: MutableRefObject<HTMLImageElement | null>;
  readonly frameReadyRef: MutableRefObject<boolean>;
  readonly loadFrame: (scopeId: number, maxWidth: number, isStillCurrent: () => boolean) => void;
  readonly resetFrame: () => void;
}

export function useFrameCapture(): FrameCaptureHandle {
  const frameImgRef = useRef<HTMLImageElement | null>(null);
  const frameReadyRef = useRef(false);
  const busyRef = useRef(false);

  const loadFrame = useCallback((scopeId: number, maxWidth: number, isStillCurrent: () => boolean) => {
    if (busyRef.current) return;

    busyRef.current = true;
    const img = new Image();
    img.onload = () => {
      busyRef.current = false;

      if (isStillCurrent()) {
        frameImgRef.current = img;
        frameReadyRef.current = true;
      }
    };
    img.onerror = () => {
      busyRef.current = false;
    };
    img.src = frameImageUrl(scopeId, maxWidth);
  }, []);

  const resetFrame = useCallback(() => {
    frameReadyRef.current = false;
    frameImgRef.current = null;
  }, []);

  return { frameImgRef, frameReadyRef, loadFrame, resetFrame };
}
