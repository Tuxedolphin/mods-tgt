<script lang="ts">
  import { TriangleAlert } from "@lucide/svelte";
  import { clashesIn } from "#lib/timetable/clashes.js";
  import { moduleCodesOf } from "#lib/timetable/modules.js";
  import type { LessonKey, TimetableModule } from "#lib/types/db_raw_types.js";
  import { loadModules } from "#lib/utils/fetch_from_cache.js";

  interface ClashesProps {
    metaData: readonly TimetableModule[];
    acadYear: string;
    semester: number;
    skipped?: readonly LessonKey[];
  }
  const { metaData, acadYear, semester, skipped }: ClashesProps = $props();

  const MAX_SHOWN = 4;
  const codes = $derived(moduleCodesOf(metaData));
  const loading = $derived(
    loadModules(codes.split(",").filter(Boolean), acadYear),
  );
</script>

{#await loading then { modules }}
  {@const clashes = clashesIn(metaData, modules, semester, skipped)}
  {#if clashes.length > 0}
    <div class="flex gap-2 rounded-field bg-base-200 p-2 text-xs">
      <TriangleAlert size={16} class="shrink-0" aria-hidden="true" />
      <ul aria-label="Clashes" class="flex flex-col gap-1">
        {#each clashes.slice(0, MAX_SHOWN) as { modules: [a, b], kind, when } (`${a}${b}${kind}${when}`)}
          <li>
            {a === b ? `Two ${a} classes` : `${a} and ${b}`}
            {kind === "exam" ? "exams clash" : "clash"},
            <span class="whitespace-nowrap">{when}</span>
          </li>
        {/each}
        {#if clashes.length > MAX_SHOWN}
          <li>and {clashes.length - MAX_SHOWN} more</li>
        {/if}
      </ul>
    </div>
  {/if}
{/await}
