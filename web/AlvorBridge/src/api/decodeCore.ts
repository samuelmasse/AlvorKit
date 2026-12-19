import type { Vec3 } from "../types/spatial";
import type { Rect4, Vec2Tuple } from "../types/ui";

export type JsonRecord = Readonly<Record<string, unknown>>;

export function isObj(value: unknown): value is JsonRecord {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function str(value: unknown, fallback = ""): string {
  return typeof value === "string" ? value : fallback;
}

export function optStr(value: unknown): string | null {
  return typeof value === "string" ? value : null;
}

export function num(value: unknown, fallback = 0): number {
  return typeof value === "number" && Number.isFinite(value) ? value : fallback;
}

export function optNum(value: unknown): number | null {
  return typeof value === "number" && Number.isFinite(value) ? value : null;
}

export function bool(value: unknown, fallback = false): boolean {
  return typeof value === "boolean" ? value : fallback;
}

export function strArr(value: unknown): string[] {
  if (!Array.isArray(value)) return [];

  const out: string[] = [];

  for (const item of value) {
    if (typeof item === "string") out.push(item);
  }

  return out;
}

export function optStrArr(value: unknown): string[] | null {
  if (!Array.isArray(value)) return null;

  return strArr(value);
}

export function numArr(value: unknown): number[] | null {
  if (!Array.isArray(value)) return null;

  const out: number[] = [];

  for (const item of value) {
    if (typeof item === "number" && Number.isFinite(item)) out.push(item);
  }

  return out;
}

export function readVec3(value: unknown): Vec3 {
  if (Array.isArray(value) && value.length >= 3) {
    return [num(value[0]), num(value[1]), num(value[2])];
  }

  return [0, 0, 0];
}

export function optVec3(value: unknown): Vec3 | null {
  if (!Array.isArray(value) || value.length < 3) return null;

  return [num(value[0]), num(value[1]), num(value[2])];
}

export function readVec2(value: unknown): Vec2Tuple {
  if (Array.isArray(value) && value.length >= 2) {
    return [num(value[0]), num(value[1])];
  }

  return [0, 0];
}

export function optVec2(value: unknown): Vec2Tuple | null {
  if (!Array.isArray(value) || value.length < 2) return null;

  return [num(value[0]), num(value[1])];
}

export function readRect4(value: unknown): Rect4 {
  if (Array.isArray(value) && value.length >= 4) {
    return [num(value[0]), num(value[1]), num(value[2]), num(value[3])];
  }

  return [0, 0, 0, 0];
}

export function optRect4(value: unknown): Rect4 | null {
  if (!Array.isArray(value) || value.length < 4) return null;

  return [num(value[0]), num(value[1]), num(value[2]), num(value[3])];
}

export function mapArr<T>(value: unknown, decode: (item: unknown) => T | null): T[] {
  if (!Array.isArray(value)) return [];

  const out: T[] = [];

  for (const item of value) {
    const decoded = decode(item);

    if (decoded !== null) out.push(decoded);
  }

  return out;
}
