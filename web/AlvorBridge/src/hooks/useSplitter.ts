import { useCallback, useRef, useState, type MouseEvent, type RefObject } from "react";

export interface SplitterHandle {
  readonly sizePx: number | null;
  readonly dragging: boolean;
  readonly onMouseDown: (event: MouseEvent<HTMLDivElement>) => void;
}

export function useSplitter(
  targetRef: RefObject<HTMLElement | null>,
  axis: "x" | "y",
  minPx: number,
  maxPx: number,
): SplitterHandle {
  const [sizePx, setSizePx] = useState<number | null>(null);
  const [dragging, setDragging] = useState(false);
  const cleanupRef = useRef<(() => void) | null>(null);

  const onMouseDown = useCallback(
    (startEv: MouseEvent<HTMLDivElement>) => {
      const pane = targetRef.current;

      if (!pane) return;

      startEv.preventDefault();
      cleanupRef.current?.();
      setDragging(true);

      const startPos = axis === "x" ? startEv.clientX : startEv.clientY;
      const rect = pane.getBoundingClientRect();
      const startSize = axis === "x" ? rect.width : rect.height;

      const onMove = (mv: globalThis.MouseEvent) => {
        const curPos = axis === "x" ? mv.clientX : mv.clientY;
        const next = Math.max(minPx, Math.min(maxPx, startSize + (curPos - startPos)));
        setSizePx(next);
      };

      const onUp = () => {
        setDragging(false);
        window.removeEventListener("mousemove", onMove);
        window.removeEventListener("mouseup", onUp);
        cleanupRef.current = null;
      };

      cleanupRef.current = onUp;
      window.addEventListener("mousemove", onMove);
      window.addEventListener("mouseup", onUp);
    },
    [axis, maxPx, minPx, targetRef],
  );

  return { sizePx, dragging, onMouseDown };
}
