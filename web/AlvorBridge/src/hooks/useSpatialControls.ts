import {
  useEffect,
  useRef,
  useState,
  type MouseEvent as ReactMouseEvent,
  type MutableRefObject,
  type RefObject,
} from "react";
import type { SpatialController } from "./useSpatialViewport";
import { cameraVectorsFromAngles, vAdd, vScale, worldBasis } from "../lib/math3d";
import { clampTooltipPosition, pickSpatialEnt } from "../lib/spatialPicking";
import { syncFreeCamToPlayer } from "../lib/spatialTypes";
import type { SpatialHit } from "../types/spatial";

const FLY_KEYS = new Set([
  "KeyW",
  "KeyA",
  "KeyS",
  "KeyD",
  "KeyQ",
  "KeyE",
  "Space",
  "ShiftLeft",
  "ShiftRight",
  "ControlLeft",
]);
const DETACH_KEYS = new Set(["KeyW", "KeyA", "KeyS", "KeyD", "KeyQ", "KeyE"]);

export interface SpatialTooltipState {
  readonly hit: SpatialHit;
  readonly left: number;
  readonly top: number;
}

export interface SpatialInputState {
  readonly dragging: boolean;
  readonly cursorPointer: boolean;
  readonly tooltip: SpatialTooltipState | null;
  readonly keysRef: MutableRefObject<Set<string>>;
  readonly hoveredIdRef: MutableRefObject<string | null>;
  readonly onCanvasMouseDown: (e: ReactMouseEvent<HTMLCanvasElement>) => void;
}

export function useSpatialControls(
  wrapRef: RefObject<HTMLDivElement | null>,
  canvasRef: RefObject<HTMLCanvasElement | null>,
  hitListRef: MutableRefObject<SpatialHit[]>,
  spatial: SpatialController,
  selectedEntId: string | null,
  onSelectEnt: (entId: string) => void,
): SpatialInputState {
  const keysRef = useRef<Set<string>>(new Set());
  const hoveredIdRef = useRef<string | null>(null);
  const dragRef = useRef({ active: false, btn: 0, x: 0, y: 0, moved: false });
  const latestRef = useRef({ spatial, selectedEntId, onSelectEnt });
  latestRef.current = { spatial, selectedEntId, onSelectEnt };

  const [dragging, setDragging] = useState(false);
  const [cursorPointer, setCursorPointer] = useState(false);
  const [tooltip, setTooltip] = useState<SpatialTooltipState | null>(null);

  const onCanvasMouseDown = (e: ReactMouseEvent<HTMLCanvasElement>) => {
    dragRef.current = { active: true, btn: e.button, x: e.clientX, y: e.clientY, moved: false };
    setDragging(true);
  };

  useEffect(() => {
    const onMouseMove = (e: MouseEvent) => {
      const { spatial: sp } = latestRef.current;
      const canvas = canvasRef.current;
      const wrap = wrapRef.current;

      if (!canvas || !wrap) return;

      if (dragRef.current.active && sp.spatialData?.camera) {
        const dx = e.clientX - dragRef.current.x;
        const dy = e.clientY - dragRef.current.y;
        if (Math.abs(dx) + Math.abs(dy) > 3) dragRef.current.moved = true;
        dragRef.current.x = e.clientX;
        dragRef.current.y = e.clientY;

        if (sp.mode === "freecam") {
          if (dragRef.current.btn === 0 && !e.shiftKey) {
            sp.freeCamRef.current.yaw -= dx * 0.0055;
            sp.freeCamRef.current.pitch = Math.max(-1.48, Math.min(1.48, sp.freeCamRef.current.pitch - dy * 0.0055));
          } else {
            const basis = worldBasis(sp.spatialData.camera.worldUp);
            const vecs = cameraVectorsFromAngles(sp.freeCamRef.current.yaw, sp.freeCamRef.current.pitch, basis);
            sp.freeCamRef.current.pos = vAdd(
              sp.freeCamRef.current.pos,
              vAdd(vScale(vecs.right, -dx * 0.03), vScale(vecs.up, dy * 0.03)),
            );
          }
        } else if (sp.mode === "top") {
          sp.topCamRef.current.panX += dx;
          sp.topCamRef.current.panY += dy;
        } else if (sp.mode === "pov" && dragRef.current.moved && Math.abs(dx) + Math.abs(dy) > 6) {
          syncFreeCamToPlayer(sp.spatialData.camera, sp.freeCamRef.current, sp.topCamRef.current, false);
          sp.setMode("freecam");
        }

        return;
      }

      const rect = canvas.getBoundingClientRect();

      if (e.clientX >= rect.left && e.clientX <= rect.right && e.clientY >= rect.top && e.clientY <= rect.bottom) {
        const hit = pickSpatialEnt(canvas, hitListRef.current, e.clientX, e.clientY);
        hoveredIdRef.current = hit ? hit.ent.id : null;
        setCursorPointer(hit !== null);

        if (hit) {
          const pos = clampTooltipPosition(wrap, e.clientX, e.clientY, 240, 86);
          setTooltip({ hit, left: pos.left, top: pos.top });
        } else {
          setTooltip(null);
        }
      } else {
        hoveredIdRef.current = null;
        setTooltip(null);
      }
    };

    const onMouseUp = (e: MouseEvent) => {
      if (!dragRef.current.active) return;

      const wasClick = !dragRef.current.moved && dragRef.current.btn === 0;
      dragRef.current.active = false;
      setDragging(false);

      if (wasClick && canvasRef.current) {
        const hit = pickSpatialEnt(canvasRef.current, hitListRef.current, e.clientX, e.clientY);

        if (hit) latestRef.current.onSelectEnt(hit.ent.id);
      }
    };

    const onKeyDown = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLElement) {
        const tag = e.target.tagName;

        if (tag === "INPUT" || tag === "SELECT" || tag === "TEXTAREA") return;
      }

      const { spatial: sp, selectedEntId: selId } = latestRef.current;

      if (e.code === "KeyF" && selId) {
        e.preventDefault();
        sp.focusEnt(selId);

        return;
      }

      if (e.code === "KeyR") {
        e.preventDefault();
        sp.resetCamera(sp.mode === "freecam");

        return;
      }

      if (FLY_KEYS.has(e.code)) {
        if (sp.mode === "pov" && DETACH_KEYS.has(e.code) && sp.spatialData?.camera) {
          syncFreeCamToPlayer(sp.spatialData.camera, sp.freeCamRef.current, sp.topCamRef.current, false);
          sp.setMode("freecam");
        }
        keysRef.current.add(e.code);
      }
    };

    const onKeyUp = (e: KeyboardEvent) => keysRef.current.delete(e.code);
    const onBlur = () => keysRef.current.clear();

    window.addEventListener("mousemove", onMouseMove);
    window.addEventListener("mouseup", onMouseUp);
    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("keyup", onKeyUp);
    window.addEventListener("blur", onBlur);

    return () => {
      window.removeEventListener("mousemove", onMouseMove);
      window.removeEventListener("mouseup", onMouseUp);
      window.removeEventListener("keydown", onKeyDown);
      window.removeEventListener("keyup", onKeyUp);
      window.removeEventListener("blur", onBlur);
    };
  }, [canvasRef, hitListRef, wrapRef]);

  useEffect(() => {
    const canvas = canvasRef.current;

    if (!canvas) return;

    const onWheel = (e: WheelEvent) => {
      const { spatial: sp } = latestRef.current;

      if (!sp.spatialData?.camera) return;

      e.preventDefault();

      if (sp.mode === "top") {
        const factor = e.deltaY < 0 ? 1.15 : 0.87;
        sp.topCamRef.current.scale = Math.max(1.2, Math.min(80, sp.topCamRef.current.scale * factor));
      } else {
        if (sp.mode === "pov") {
          syncFreeCamToPlayer(sp.spatialData.camera, sp.freeCamRef.current, sp.topCamRef.current, false);
          sp.setMode("freecam");
        }
        const basis = worldBasis(sp.spatialData.camera.worldUp);
        const vecs = cameraVectorsFromAngles(sp.freeCamRef.current.yaw, sp.freeCamRef.current.pitch, basis);
        sp.freeCamRef.current.pos = vAdd(sp.freeCamRef.current.pos, vScale(vecs.forward, e.deltaY < 0 ? 1.8 : -1.8));
      }
    };

    canvas.addEventListener("wheel", onWheel, { passive: false });

    return () => canvas.removeEventListener("wheel", onWheel);
  }, [canvasRef]);

  return { dragging, cursorPointer, tooltip, keysRef, hoveredIdRef, onCanvasMouseDown };
}
