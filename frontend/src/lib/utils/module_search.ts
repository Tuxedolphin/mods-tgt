import type { ModSummary } from "$lib/types/mod_summaries";

const MAX_RESULTS = 30;

/**
 * Ranks modules for a search box: exact code, then code prefix, then code containing the
 * query, then titles. Within a rank, modules offered in `semester` come first, then by code.
 * A plain scan over ~7,000 modules takes about a millisecond, so no index is built.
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

  const ranked: { module: ModSummary; rank: number }[] = [];
  for (const module of modules) {
    const rank = rankOf(module, term, compactTerm);
    if (rank !== undefined) ranked.push({ module, rank });
  }

  return ranked
    .sort(
      (a, b) =>
        a.rank - b.rank ||
        Number(!a.module.semesters.includes(semester)) -
          Number(!b.module.semesters.includes(semester)) ||
        a.module.moduleCode.localeCompare(b.module.moduleCode),
    )
    .slice(0, limit)
    .map((r) => r.module);
}

function rankOf(
  module: ModSummary,
  term: string,
  compactTerm: string,
): number | undefined {
  const code = module.moduleCode.toLowerCase();
  if (code === compactTerm) return 0;
  if (code.startsWith(compactTerm)) return 1;
  if (code.includes(compactTerm)) return 2;

  const title = module.title.toLowerCase();
  if (title.startsWith(term)) return 3;
  if (title.includes(` ${term}`)) return 4;
  if (title.includes(term)) return 5;
  return undefined;
}
