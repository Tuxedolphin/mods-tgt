import type { ModSummary } from "../types/mod_summaries";
import type { Module } from "../types/modules";

const NUSMODS_API = "https://api.nusmods.com/v2";
const STORAGE_PREFIX = "Zhun:";

// Parsed once per page load; sessionStorage only saves the download across reloads
const memory = new Map<string, unknown>();
const inFlight = new Map<string, Promise<unknown>>();

function readStored<T>(key: string): T | undefined {
  try {
    const stored = sessionStorage.getItem(STORAGE_PREFIX + key);
    return stored ? (JSON.parse(stored) as T) : undefined;
  } catch {
    return undefined;
  }
}

function store(key: string, value: unknown) {
  try {
    sessionStorage.setItem(STORAGE_PREFIX + key, JSON.stringify(value));
  } catch {
    // Storage full or blocked: the in-memory copy still serves this page
  }
}

/**
 * Fetches NUSMods data once per page load. Concurrent callers share one request, and only
 * successful responses are cached, so a failed download is retried next time.
 */
async function getCached<T>(key: string, url: string): Promise<T> {
  if (memory.has(key)) return memory.get(key) as T;

  const stored = readStored<T>(key);
  if (stored !== undefined) {
    memory.set(key, stored);
    return stored;
  }

  let request = inFlight.get(key) as Promise<T> | undefined;
  if (!request) {
    request = (async () => {
      const response = await fetch(url);
      if (!response.ok) {
        throw new Error(`NUSMods returned ${response.status} for ${url}`);
      }
      const value = (await response.json()) as T;
      memory.set(key, value);
      store(key, value);
      return value;
    })().finally(() => inFlight.delete(key));
    inFlight.set(key, request);
  }
  return request;
}

export function getListOfModsSummary(acadYear: string): Promise<ModSummary[]> {
  return getCached(
    `modSummary-${acadYear}`,
    `${NUSMODS_API}/${acadYear}/moduleList.json`,
  );
}

export function getFullModInfo(
  moduleCode: string,
  acadYear: string,
): Promise<Module> {
  return getCached(
    `${moduleCode}-${acadYear}`,
    `${NUSMODS_API}/${acadYear}/modules/${moduleCode}.json`,
  );
}

/** Loads several modules, reporting the ones that couldn't be fetched instead of failing. */
export async function loadModules(
  moduleCodes: Iterable<string>,
  acadYear: string,
): Promise<{ modules: Map<string, Module>; failed: string[] }> {
  const codes = [...new Set(moduleCodes)];
  const results = await Promise.allSettled(
    codes.map((code) => getFullModInfo(code, acadYear)),
  );
  const modules = new Map<string, Module>();
  const failed: string[] = [];
  results.forEach((result, i) => {
    if (result.status === "fulfilled") modules.set(codes[i], result.value);
    else failed.push(codes[i]);
  });
  return { modules, failed };
}
