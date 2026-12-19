import type { EntSortMode } from "../types/ents";
import { isObj } from "./decodeCore";

export interface MutationResult<T> {
  readonly ok: boolean;
  readonly status: number;
  readonly data: T | null;
  readonly error: string | null;
}

export interface EntsQueryParams {
  readonly arena: string;
  readonly bag: string;
  readonly category: string;
  readonly has: string;
  readonly search: string;
  readonly sort: EntSortMode;
  readonly offset: number;
  readonly limit: number;
}

let cachedToken: string | null = null;

export function getBridgeToken(): string {
  if (cachedToken !== null) return cachedToken;

  const meta = document.querySelector('meta[name="bridge-token"]');
  cachedToken = meta?.getAttribute("content") ?? "";

  return cachedToken;
}

export function parseJsonSafe(text: string): unknown {
  if (!text) return null;

  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

function readErrorMessage(raw: unknown, fallback: string): string {
  if (isObj(raw)) {
    if (typeof raw.error === "string" && raw.error) return raw.error;
    if (typeof raw.message === "string" && raw.message) return raw.message;
  }

  return fallback;
}

export async function fetchDecoded<T>(url: string, decode: (raw: unknown) => T | null): Promise<T | null> {
  try {
    const res = await fetch(url);

    if (!res.ok) return null;

    const raw = parseJsonSafe(await res.text());

    return decode(raw);
  } catch {
    return null;
  }
}

export async function fetchDecodedStrict<T>(url: string, decode: (raw: unknown) => T | null): Promise<T> {
  const res = await fetch(url);
  const raw = parseJsonSafe(await res.text());

  if (!res.ok) {
    throw new Error(readErrorMessage(raw, `HTTP ${res.status}`));
  }

  const decoded = decode(raw);

  if (decoded === null) {
    throw new Error("Invalid JSON response payload.");
  }

  return decoded;
}

export async function bridgeMutate<T>(
  url: string,
  method: "POST" | "PATCH" | "DELETE",
  body: unknown,
  decode: (raw: unknown) => T | null,
): Promise<MutationResult<T>> {
  const headers: Record<string, string> = {};
  const token = getBridgeToken();

  if (token) headers["X-Bridge-Token"] = token;
  if (body !== undefined && body !== null) headers["Content-Type"] = "application/json";

  try {
    const res = await fetch(url, {
      method,
      headers,
      body: body !== undefined && body !== null ? JSON.stringify(body) : undefined,
    });
    const raw = parseJsonSafe(await res.text());

    if (!res.ok) {
      return {
        ok: false,
        status: res.status,
        data: decode(raw),
        error: readErrorMessage(raw, `HTTP ${res.status}`),
      };
    }

    return { ok: true, status: res.status, data: decode(raw), error: null };
  } catch (err) {
    const message = err instanceof Error ? err.message : String(err);

    return { ok: false, status: 0, data: null, error: message };
  }
}

export function buildEntsUrl(scopeId: number, query: EntsQueryParams): string {
  const qs = new URLSearchParams();

  if (query.arena) qs.set("arena", query.arena);
  if (query.bag) qs.set("bag", query.bag);
  if (query.category) qs.set("category", query.category);
  if (query.has) qs.set("has", query.has);
  if (query.search.trim()) qs.set("q", query.search.trim());
  if (query.sort && query.sort !== "relevance") qs.set("sort", query.sort);
  if (query.offset > 0) qs.set("offset", String(query.offset));
  qs.set("limit", String(query.limit));

  return `/api/scopes/${scopeId}/ents?${qs.toString()}`;
}
