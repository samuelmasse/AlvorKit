import type {
  BoxValue,
  EntArrayValue,
  EntHandleValue,
  EntRefValue,
  Mat4Value,
  Vec2Value,
  Vec3Value,
  Vec4Value,
} from "../types/ents";
import { formatNum } from "./format";

export function isPlainRecord(v: unknown): v is Readonly<Record<string, unknown>> {
  return typeof v === "object" && v !== null && !Array.isArray(v);
}

export function isVec2Value(v: unknown): v is Vec2Value {
  return isPlainRecord(v) && v.kind === "vec2" && typeof v.x === "number" && typeof v.y === "number";
}

export function isVec3Value(v: unknown): v is Vec3Value {
  return (
    isPlainRecord(v) &&
    v.kind === "vec3" &&
    typeof v.x === "number" &&
    typeof v.y === "number" &&
    typeof v.z === "number"
  );
}

export function isVec4Value(v: unknown): v is Vec4Value {
  return (
    isPlainRecord(v) &&
    (v.kind === "vec4" || v.kind === "quat") &&
    typeof v.x === "number" &&
    typeof v.y === "number" &&
    typeof v.z === "number" &&
    typeof v.w === "number"
  );
}

export function isMat4Value(v: unknown): v is Mat4Value {
  return isPlainRecord(v) && v.kind === "mat4" && v.translation !== undefined && v.translation !== null;
}

export function isBoxValue(v: unknown): v is BoxValue {
  return (
    isPlainRecord(v) &&
    (v.kind === "box2" || v.kind === "box3") &&
    v.min !== undefined &&
    v.min !== null &&
    v.max !== undefined &&
    v.max !== null
  );
}

export function isEntRefValue(v: unknown): v is EntRefValue {
  return isPlainRecord(v) && v.kind === "ent";
}

export function isEntArrayValue(v: unknown): v is EntArrayValue {
  return isPlainRecord(v) && v.kind === "entArray" && Array.isArray(v.items);
}

export function isEntHandleValue(v: unknown): v is EntHandleValue {
  return isPlainRecord(v) && v.kind === "entHandle";
}

export function summarizeObject(
  obj: Readonly<Record<string, unknown>>,
  entries: readonly (readonly [string, unknown])[],
): string {
  if (typeof obj.Kind === "string" && typeof obj.Tag === "string" && obj.Kind && obj.Tag) {
    return `${obj.Kind} · ${obj.Tag.split(/[\\/]/).pop() ?? obj.Tag}`;
  }

  if (typeof obj.Tag === "string" && obj.Tag) {
    return obj.Tag.split(/[\\/]/).pop() ?? obj.Tag;
  }

  if (typeof obj.Name === "string" && obj.Name) {
    return obj.Name;
  }

  const parts: string[] = [];

  for (const [k, val] of entries.slice(0, 3)) {
    if (val === null || val === undefined) continue;

    if (isVec3Value(val)) {
      parts.push(`${k}: (${formatNum(val.x)}, ${formatNum(val.y)}, ${formatNum(val.z)})`);
      continue;
    }

    if (isVec2Value(val)) {
      parts.push(`${k}: (${formatNum(val.x)}, ${formatNum(val.y)})`);
      continue;
    }

    if (typeof val === "object") continue;

    parts.push(`${k}: ${String(val)}`);
  }

  return parts.length > 0 ? parts.join(" · ") : `${entries.length} fields`;
}

export function isUiWrapperType(valueType: string | null | undefined): boolean {
  if (!valueType) return false;

  return valueType.includes("UiProp`") || valueType.includes("UiValue`") || valueType.endsWith(".UiText");
}

export type ScalarParseResult =
  { readonly ok: true; readonly value: unknown } | { readonly ok: false; readonly error: string };

export function parseScalarInput(raw: string, valueType: string): ScalarParseResult {
  const vt = valueType || "";

  if (vt.endsWith(".String") || vt.includes("System.String") || vt.endsWith(".UiText")) {
    return { ok: true, value: raw };
  }

  if (vt.includes("Vec2") || vt.includes("Vec3") || vt.includes("Vec4") || vt.includes("Quat")) {
    const cleaned = raw.trim().replace(/^[([ ]|[)\]]$/g, "");
    const parts = cleaned
      .split(/[,\s]+/)
      .filter(Boolean)
      .map(Number);

    if (parts.length >= 2 && parts.every(Number.isFinite)) return { ok: true, value: parts };

    return { ok: false, error: "Expected comma-separated numbers (e.g. 1, 2, 3)." };
  }

  if (vt.includes("Box2") || vt.includes("Box3")) {
    try {
      return { ok: true, value: JSON.parse(raw) };
    } catch {
      return { ok: false, error: 'Expected JSON object {"min":[...],"max":[...]}.' };
    }
  }

  if (raw.trim() === "null") return { ok: true, value: null };

  const num = Number(raw.trim());

  if (Number.isFinite(num)) return { ok: true, value: num };

  return { ok: false, error: `Invalid numeric value '${raw}'.` };
}
