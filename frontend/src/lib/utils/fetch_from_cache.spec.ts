import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const DAY = 24 * 60 * 60 * 1000;
const URL_CS2100 = "https://api.nusmods.com/v2/2026-2027/modules/CS2100.json";

/** An in-memory stand-in for one Cache Storage bucket. */
function fakeCaches() {
  const entries = new Map<string, Response>();
  return {
    entries,
    storage: {
      open: async () => ({
        match: async (url: string) => entries.get(url)?.clone(),
        put: async (url: string, response: Response) => {
          entries.set(url, response);
        },
      }),
    },
  };
}

const cachedAt = (body: unknown, fetchedAt: number) =>
  new Response(JSON.stringify(body), {
    headers: { "x-fetched-at": String(fetchedAt) },
  });

async function freshModule() {
  vi.resetModules();
  return import("./fetch_from_cache");
}

describe("getFullModInfo", () => {
  let cache: ReturnType<typeof fakeCaches>;
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    cache = fakeCaches();
    vi.stubGlobal("caches", cache.storage);
    vi.stubGlobal("fetch", fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => vi.unstubAllGlobals());

  it("downloads once, then serves later calls from memory and the cache", async () => {
    fetchMock.mockResolvedValue(Response.json({ title: "new" }));
    const { getFullModInfo } = await freshModule();

    const [a, b] = await Promise.all([
      getFullModInfo("CS2100", "2026-2027"),
      getFullModInfo("CS2100", "2026-2027"),
    ]);
    expect(a).toEqual({ title: "new" });
    expect(b).toEqual({ title: "new" });
    expect(fetchMock).toHaveBeenCalledTimes(1);
    await vi.waitFor(() => expect(cache.entries.has(URL_CS2100)).toBe(true));
  });

  it("uses a cached copy younger than a day without downloading", async () => {
    cache.entries.set(URL_CS2100, cachedAt({ title: "cached" }, Date.now()));
    const { getFullModInfo } = await freshModule();

    expect(await getFullModInfo("CS2100", "2026-2027")).toEqual({
      title: "cached",
    });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("downloads again once the cached copy is a day old", async () => {
    cache.entries.set(
      URL_CS2100,
      cachedAt({ title: "old" }, Date.now() - DAY - 1),
    );
    fetchMock.mockResolvedValue(Response.json({ title: "new" }));
    const { getFullModInfo } = await freshModule();

    expect(await getFullModInfo("CS2100", "2026-2027")).toEqual({
      title: "new",
    });
  });

  it("falls back to an old copy when NUSMods can't be reached", async () => {
    cache.entries.set(
      URL_CS2100,
      cachedAt({ title: "old" }, Date.now() - DAY - 1),
    );
    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));
    const { getFullModInfo } = await freshModule();

    expect(await getFullModInfo("CS2100", "2026-2027")).toEqual({
      title: "old",
    });
  });

  it("reports a failure with nothing cached, and retries next time", async () => {
    fetchMock.mockResolvedValueOnce(new Response("", { status: 503 }));
    const { getFullModInfo } = await freshModule();

    await expect(getFullModInfo("CS2100", "2026-2027")).rejects.toThrow(/503/);
    fetchMock.mockResolvedValueOnce(Response.json({ title: "new" }));
    expect(await getFullModInfo("CS2100", "2026-2027")).toEqual({
      title: "new",
    });
  });

  it("still works where Cache Storage is unavailable", async () => {
    vi.stubGlobal("caches", {
      open: () => Promise.reject(new Error("SecurityError")),
    });
    fetchMock.mockResolvedValue(Response.json({ title: "new" }));
    const { getFullModInfo } = await freshModule();

    expect(await getFullModInfo("CS2100", "2026-2027")).toEqual({
      title: "new",
    });
  });
});
