import type {
  BridgeSpatialCamera,
  BridgeSpatialEnt,
  BridgeSpatialSnapshot,
  FreeCamState,
  SpatialHit,
  SpatialMode,
  TopCamState,
  Vec3,
} from "../types/spatial";
import { anglesFromForward, cameraVectorsFromAngles, vAdd, vLen, vNorm, vScale, vSub, worldBasis } from "./math3d";

export interface ViewportRect {
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}

export interface ProjectedPoint {
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

export type ProjectFn = (pt: Vec3) => ProjectedPoint | null;

export type DrawSegFn = (a: Vec3, b: Vec3, stroke: string, lw?: number, dash?: readonly number[]) => void;

export interface SpatialSceneInput {
  readonly spatialData: BridgeSpatialSnapshot;
  readonly mode: SpatialMode;
  readonly freeCam: FreeCamState;
  readonly topCam: TopCamState;
  readonly showFrame: boolean;
  readonly frameImg: HTMLImageElement | null;
  readonly frameReady: boolean;
  readonly frameOpacity: number;
  readonly showLinks: boolean;
  readonly showProps: boolean;
  readonly hiddenCats: ReadonlySet<string>;
  readonly selectedEntId: string | null;
  readonly hoveredEntId: string | null;
  readonly hitListOut: SpatialHit[];
}

export function isSpatialEntVisible(
  ent: BridgeSpatialEnt,
  showProps: boolean,
  hiddenCats: ReadonlySet<string>,
): boolean {
  const c = (ent.category ?? "prop").toLowerCase();

  if (c === "prop" && !showProps) return false;

  return !hiddenCats.has(c);
}

export function computeViewportRect(w: number, h: number, cam: BridgeSpatialCamera, fitAspect: boolean): ViewportRect {
  if (!fitAspect) return { x: 0, y: 0, w, h };

  const aspect = cam.viewportWidth > 0 && cam.viewportHeight > 0 ? cam.viewportWidth / cam.viewportHeight : 16 / 9;
  let vw = w;
  let vh = w / aspect;

  if (vh > h) {
    vh = h;
    vw = h * aspect;
  }

  return { x: (w - vw) * 0.5, y: (h - vh) * 0.5, w: vw, h: vh };
}

export function syncFreeCamToPlayer(
  cam: BridgeSpatialCamera,
  freeCam: FreeCamState,
  topCam: TopCamState,
  offsetBack: boolean,
): void {
  const basis = worldBasis(cam.worldUp);
  const ang = anglesFromForward(cam.forward, basis);
  freeCam.yaw = ang.yaw;
  freeCam.pitch = offsetBack ? Math.max(-0.9, ang.pitch - 0.18) : ang.pitch;
  const back: Vec3 = offsetBack ? vScale(vNorm(cam.forward, basis.fwd), -4.5) : [0, 0, 0];
  const lift: Vec3 = offsetBack ? vScale(basis.up, 2.0) : [0, 0, 0];
  freeCam.pos = vAdd(vAdd(cam.position, back), lift);
  freeCam.initialized = true;
  topCam.panX = 0;
  topCam.panY = 0;
}

export function focusSpatialOnEnt(spatialData: BridgeSpatialSnapshot, entId: string, freeCam: FreeCamState): boolean {
  if (!spatialData.camera) return false;

  const target = spatialData.ents.find((e) => e.id === entId);

  if (!target) return false;

  const basis = worldBasis(spatialData.camera.worldUp);
  const dist = Math.max(2.5, (target.radius || 0.6) * 4.2);
  const dir = freeCam.initialized
    ? vNorm(vSub(freeCam.pos, target.position), vScale(basis.fwd, -1))
    : vScale(basis.fwd, -1);
  freeCam.pos = vAdd(
    vAdd(target.position, vScale(dir, dist)),
    vScale(basis.up, Math.max(0.8, (target.radius || 0.5) * 1.1)),
  );
  const look = vSub(target.position, freeCam.pos);
  const ang = anglesFromForward(look, basis);
  freeCam.yaw = ang.yaw;
  freeCam.pitch = ang.pitch;
  freeCam.initialized = true;

  return true;
}

export function stepFreeCamKeys(
  cam: BridgeSpatialCamera,
  freeCam: FreeCamState,
  keys: ReadonlySet<string>,
  dt: number,
): void {
  const basis = worldBasis(cam.worldUp);
  const vecs = cameraVectorsFromAngles(freeCam.yaw, freeCam.pitch, basis);
  let move: Vec3 = [0, 0, 0];

  if (keys.has("KeyW")) move = vAdd(move, vecs.forward);
  if (keys.has("KeyS")) move = vSub(move, vecs.forward);
  if (keys.has("KeyD")) move = vAdd(move, vecs.right);
  if (keys.has("KeyA")) move = vSub(move, vecs.right);
  if (keys.has("KeyE") || keys.has("Space")) move = vAdd(move, basis.up);
  if (keys.has("KeyQ") || keys.has("ControlLeft")) move = vSub(move, basis.up);

  const len = vLen(move);

  if (len > 1e-4) {
    const boost = keys.has("ShiftLeft") || keys.has("ShiftRight") ? 3.2 : 1.0;
    freeCam.pos = vAdd(freeCam.pos, vScale(move, (freeCam.speed * boost * dt) / len));
  }
}
