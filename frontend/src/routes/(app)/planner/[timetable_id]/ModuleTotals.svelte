<script lang="ts">
  import { moduleCodesOf, moduleTotals } from "#lib/timetable/modules.js";
  import type { TimetableModule } from "#lib/types/db_raw_types.js";
  import { loadModules } from "#lib/utils/fetch_from_cache.js";

  interface ModuleTotalsProps {
    metaData: readonly TimetableModule[];
    acadYear: string;
  }
  const { metaData, acadYear }: ModuleTotalsProps = $props();

  const codes = $derived(moduleCodesOf(metaData));
  const loading = $derived(
    loadModules(codes.split(",").filter(Boolean), acadYear),
  );

  function describe(modules: Parameters<typeof moduleTotals>[1]): string {
    const { taken, taught, credits } = moduleTotals(metaData, modules);
    return [
      taken > 0 && `${taken} ${taken === 1 ? "module" : "modules"}`,
      taken > 0 && credits !== null && `${credits} MCs`,
      taught > 0 && `TA for ${taught}`,
    ]
      .filter(Boolean)
      .join(" · ");
  }
</script>

<span class="text-xs text-base-content/80">
  {#await loading}{describe(new Map())}{:then { modules }}{describe(
      modules,
    )}{/await}
</span>
