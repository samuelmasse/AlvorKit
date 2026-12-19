import type { BridgeEntComponentInfo } from "../types/ents";
import type { BridgeScopeGraph, BridgeScopeNode, OrderedScopeNode } from "../types/session";

export const CAT_COLORS: Readonly<Record<string, string>> = {
  player: "#f2c94c",
  enemy: "#ff5c5c",
  ally: "#4ea1ff",
  actor: "#ff9f43",
  vehicle: "#b388ff",
  item: "#ffd166",
  machine: "#2dd4bf",
  light: "#fde047",
  ui: "#c4b5fd",
  prop: "#6b7280",
};

export const UI_KIND_COLORS: Readonly<Record<string, string>> = {
  Root: "#c4b5fd",
  Button: "#f2c94c",
  Text: "#58a6ff",
  Image: "#3fb950",
  Custom: "#ffa657",
  Panel: "#39d3b8",
  Container: "#a5b4fc",
  Box: "#8b949e",
};

export function catColor(cat: string | null | undefined): string {
  const key = (cat ?? "").toLowerCase();

  return CAT_COLORS[key] ?? "#8b949e";
}

export function uiKindColor(kind: string): string {
  return UI_KIND_COLORS[kind] ?? "#8b949e";
}

export function shortType(fullName: string | null | undefined): string {
  if (!fullName) return "";

  const dot = fullName.lastIndexOf(".");
  const name = dot >= 0 ? fullName.slice(dot + 1) : fullName;
  const tick = name.indexOf("`");

  return tick >= 0 ? name.slice(0, tick) : name;
}

export function shortAttr(fullName: string | null | undefined): string {
  const s = shortType(fullName);

  return s.endsWith("Attribute") ? s.slice(0, -"Attribute".length) : s;
}

export function shortBag(name: string): string {
  let s = shortType(name);

  if (s.endsWith("Bag") && s.length > 3) s = s.slice(0, -3);
  if (s.startsWith("World") && s.length > 5) s = s.slice(5);

  return s;
}

export function shortGroup(groupName: string | null | undefined): string {
  if (!groupName) return "Components";

  return groupName.endsWith("Components") && groupName.length > 10 ? groupName.slice(0, -10) : groupName;
}

export function shortCompField(displayName: string): string {
  const dot = displayName.indexOf(".");

  return dot >= 0 ? displayName.slice(dot + 1) : displayName;
}

export function roleBucket(role: string): "ECS" | "Resources" | "Services" {
  if (role.startsWith("ECS")) return "ECS";
  if (role === "GPU" || role === "Audio") return "Resources";

  return "Services";
}

export function formatTime(iso: string): string {
  const d = new Date(iso);

  if (Number.isNaN(d.getTime())) return "--:--:--";

  const p2 = (n: number) => String(n).padStart(2, "0");
  const p3 = (n: number) => String(n).padStart(3, "0");

  return `${p2(d.getHours())}:${p2(d.getMinutes())}:${p2(d.getSeconds())}.${p3(d.getMilliseconds())}`;
}

export function formatNum(n: unknown): string {
  if (typeof n !== "number" || !Number.isFinite(n)) return String(n);
  if (Number.isInteger(n)) return String(n);

  return Number(n.toFixed(3)).toString();
}

export function formatDist(d: number | null | undefined): string {
  if (typeof d !== "number" || !Number.isFinite(d)) return "";

  return d < 10 ? `${d.toFixed(1)}m` : `${Math.round(d)}m`;
}

export function orderedNodes(nodes: readonly BridgeScopeNode[]): OrderedScopeNode[] {
  const byParent = new Map<number, BridgeScopeNode[]>();

  for (const n of nodes) {
    const key = n.parentId === null ? -1 : n.parentId;
    const list = byParent.get(key);

    if (list) list.push(n);
    else byParent.set(key, [n]);
  }

  const out: OrderedScopeNode[] = [];
  const seen = new Set<number>();

  function walk(parentId: number, depth: number): void {
    const kids = byParent.get(parentId);

    if (!kids) return;

    kids.sort((a, b) => (a.lifecycle === "Active" ? 0 : 1) - (b.lifecycle === "Active" ? 0 : 1) || a.id - b.id);

    for (const k of kids) {
      seen.add(k.id);
      out.push({ node: k, depth });
      walk(k.id, depth + 1);
    }
  }

  walk(-1, 0);

  for (const n of nodes) {
    if (!seen.has(n.id)) out.push({ node: n, depth: 0 });
  }

  return out;
}

export function isCountOnlyGraphUpdate(prev: BridgeScopeGraph | null, next: BridgeScopeGraph | null): boolean {
  if (!prev || !next || prev.revision !== next.revision) return false;
  if (prev.nodes.length !== next.nodes.length) return false;

  for (let i = 0; i < prev.nodes.length; i++) {
    const a = prev.nodes[i];
    const b = next.nodes[i];

    if (
      !a ||
      !b ||
      a.id !== b.id ||
      a.parentId !== b.parentId ||
      a.lifecycle !== b.lifecycle ||
      a.label !== b.label ||
      a.serviceCount !== b.serviceCount ||
      a.scopeType !== b.scopeType
    ) {
      return false;
    }
  }

  return true;
}

export function compSig(c: BridgeEntComponentInfo): string {
  return `${c.display}\0${c.editable ? 1 : 0}\0${JSON.stringify(c.value)}`;
}
