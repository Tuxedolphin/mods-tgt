import type { ModSummary } from "../types/mod_summaries";
import type { Module } from "../types/modules";

const NUSMODS_API = "https://api.nusmods.com/v2";
const CACHE_NAME = "nusmods-v1";
// NUSMods updates a few times a term; a day keeps lessons fresh without re-downloading per visit
const MAX_AGE_MS = 24 * 60 * 60 * 1000;
const FETCHED_AT = "x-fetched-at";

const memory = new Map<string, unknown>();
const inFlight = new Map<string, Promise<unknown>>();

async function openCache(): Promise<Cache | undefined> {
  try {
    return await caches.open(CACHE_NAME);
  } catch {
    // No Cache Storage (an insecure origin or a locked-down browser): memory still serves the page
    return undefined;
  }
}

async function download<T>(url: string): Promise<T> {
  const cache = await openCache();
  const cached = await cache?.match(url);
  const age = Date.now() - Number(cached?.headers.get(FETCHED_AT) ?? 0);
  if (cached && age < MAX_AGE_MS) return (await cached.json()) as T;

  let response: Response;
  try {
    response = await fetch(url);
  } catch (error) {
    // Offline or NUSMods down: yesterday's copy beats nothing
    if (cached) return (await cached.json()) as T;
    throw error;
  }
  if (!response.ok) {
    if (cached) return (await cached.json()) as T;
    throw new Error(`NUSMods returned ${response.status} for ${url}`);
  }

  const body = await response.text();
  void cache
    ?.put(
      url,
      new Response(body, {
        headers: {
          "content-type": "application/json",
          [FETCHED_AT]: String(Date.now()),
        },
      }),
    )
    .catch(() => {});
  return JSON.parse(body) as T;
}

/**
 * Fetches NUSMods data, kept in memory for the page and in Cache Storage for a day. Concurrent
 * callers share one request, and failures aren't cached, so they're retried next time.
 */
function getCached<T>(key: string, url: string): Promise<T> {
  if (memory.has(key)) return Promise.resolve(memory.get(key) as T);

  let request = inFlight.get(key) as Promise<T> | undefined;
  if (!request) {
    request = download<T>(url)
      .then((value) => {
        memory.set(key, value);
        return value;
      })
      .finally(() => inFlight.delete(key));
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
