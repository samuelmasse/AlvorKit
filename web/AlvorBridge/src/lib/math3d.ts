import type { Vec3 } from "../types/spatial";

export interface WorldBasis {
  readonly up: Vec3;
  readonly fwd: Vec3;
  readonly right: Vec3;
}

export interface CameraAngles {
  readonly yaw: number;
  readonly pitch: number;
}

export interface CameraVectors {
  readonly forward: Vec3;
  readonly right: Vec3;
  readonly up: Vec3;
}

export function vAdd(a: Vec3, b: Vec3): Vec3 {
  return [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
}

export function vSub(a: Vec3, b: Vec3): Vec3 {
  return [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
}

export function vScale(a: Vec3, s: number): Vec3 {
  return [a[0] * s, a[1] * s, a[2] * s];
}

export function vDot(a: Vec3, b: Vec3): number {
  return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
}

export function vCross(a: Vec3, b: Vec3): Vec3 {
  return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
}

export function vLen(a: Vec3): number {
  return Math.hypot(a[0], a[1], a[2]);
}

export function vNorm(a: Vec3, fallback: Vec3 = [1, 0, 0]): Vec3 {
  const l = vLen(a);

  return l > 1e-6 ? [a[0] / l, a[1] / l, a[2] / l] : fallback;
}

export function worldBasis(worldUpRaw: Vec3 | null | undefined): WorldBasis {
  const up = vNorm(worldUpRaw ?? [0, 1, 0], [0, 1, 0]);

  if (Math.abs(up[2]) > 0.5) {
    return { up: [0, 0, 1], fwd: [1, 0, 0], right: [0, -1, 0] };
  }

  return { up: [0, 1, 0], fwd: [0, 0, -1], right: [1, 0, 0] };
}

export function anglesFromForward(fwd: Vec3, basis: WorldBasis): CameraAngles {
  const f = vNorm(fwd, basis.fwd);
  const pitch = Math.asin(Math.max(-0.995, Math.min(0.995, vDot(f, basis.up))));
  const yaw = Math.atan2(-vDot(f, basis.right), vDot(f, basis.fwd));

  return { yaw, pitch };
}

export function cameraVectorsFromAngles(yaw: number, pitch: number, basis: WorldBasis): CameraVectors {
  const cp = Math.cos(pitch);
  const sp = Math.sin(pitch);
  const cy = Math.cos(yaw);
  const sy = Math.sin(yaw);
  const horiz = vSub(vScale(basis.fwd, cy), vScale(basis.right, sy));
  const forward = vNorm(vAdd(vScale(horiz, cp), vScale(basis.up, sp)), basis.fwd);
  const right = vNorm(vCross(forward, basis.up), basis.right);
  const up = vNorm(vCross(right, forward), basis.up);

  return { forward, right, up };
}
