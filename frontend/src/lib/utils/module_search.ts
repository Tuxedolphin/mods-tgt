import type { ModSummary } from "#lib/types/mod_summaries.js";

const MAX_RESULTS = 30;
const RANKS = 6;

interface Entry {
  module: ModSummary;
  code: string;
  title: string;
}

// Lowercased once per module list rather than on every keystroke
const prepared = new WeakMap<readonly ModSummary[], Entry[]>();

function entriesOf(modules: readonly ModSummary[]): Entry[] {
  let entries = prepared.get(modules);
  if (!entries) {
    entries = modules.map((module) => ({
      module,
      code: module.moduleCode.toLowerCase(),
      title: module.title.toLowerCase(),
    }));
    prepared.set(modules, entries);
  }
  return entries;
}

/**
 * Ranks modules for a search box: exact code, then code prefix, then code containing the
 * query, then titles. Within a rank, modules offered in `semester` come first, then by code.
 * One-letter queries match nearly everything, so matches go into a bucket per rank and only the
 * buckets needed to fill `limit` are sorted.
 */
export function searchModules(
  modules: readonly ModSummary[],
  query: string,
  semester: number,
  limit = MAX_RESULTS,
): ModSummary[] {
  const term = query.trim().toLowerCase();
  if (!term) return [];
  const compactTerm = term.replace(/\s+/g, "");

  // Even buckets hold modules offered this semester, odd ones the rest
  const buckets: Entry[][] = Array.from({ length: RANKS * 2 }, () => []);
  for (const entry of entriesOf(modules)) {
    const rank = rankOf(entry, term, compactTerm);
    if (rank === undefined) continue;
    const offered = entry.module.semesters.includes(semester);
    buckets[rank * 2 + (offered ? 0 : 1)].push(entry);
  }

  const results: ModSummary[] = [];
  for (const bucket of buckets) {
    if (results.length >= limit) break;
    // Codes are plain ASCII, so a direct comparison orders them like localeCompare, but faster
    bucket.sort((a, b) => (a.code < b.code ? -1 : a.code > b.code ? 1 : 0));
    for (const entry of bucket) {
      if (results.length >= limit) break;
      results.push(entry.module);
    }
  }
  return results;
}

function rankOf(
  { code, title }: Entry,
  term: string,
  compactTerm: string,
): number | undefined {
  if (code === compactTerm) return 0;
  if (code.startsWith(compactTerm)) return 1;
  if (code.includes(compactTerm)) return 2;
  if (title.startsWith(term)) return 3;
  if (title.includes(` ${term}`)) return 4;
  if (title.includes(term)) return 5;
  return undefined;
}
