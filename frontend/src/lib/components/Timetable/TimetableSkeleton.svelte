<script lang="ts">
  import { HOUR_HEIGHT_REM } from "#lib/timetable/week.js";
  const { toolbar = true }: { toolbar?: boolean } = $props();

  // Placeholder lessons as [day, start hour offset, length in hours], spread like a real week
  const BLOCKS = [
    [0, 1, 2],
    [0, 4, 1],
    [1, 0, 1],
    [1, 3, 2],
    [2, 2, 2],
    [2, 6, 1],
    [3, 1, 1],
    [3, 4, 2],
    [4, 0, 2],
    [4, 5, 1],
  ] as const;
  const HOURS = 10;
</script>

<div aria-hidden="true">
  {#if toolbar}
    <div class="mb-2 flex gap-1.5">
      <div class="h-8 w-16 skeleton rounded-full"></div>
      <div class="h-8 w-20 skeleton rounded-full"></div>
      <div class="h-8 w-14 skeleton rounded-full"></div>
    </div>
  {/if}
  <div class="grid grid-cols-[2.5rem_repeat(5,minmax(4rem,1fr))]">
    <div></div>
    {#each { length: 5 }, day (day)}
      <div class="flex h-7 items-center justify-center bg-base-200">
        <div class="h-2.5 w-8 skeleton"></div>
      </div>
    {/each}
    <div style:height="{HOURS * HOUR_HEIGHT_REM}rem"></div>
    {#each { length: 5 }, day (day)}
      <div
        class="relative border-b border-l border-base-300 {day === 4
          ? 'border-r'
          : ''}"
      >
        {#each BLOCKS.filter(([d]) => d === day) as [, start, length], i (i)}
          <div
            class="absolute inset-x-0.5 skeleton rounded-lg"
            style:top="{(start / HOURS) * 100}%"
            style:height="calc({(length / HOURS) * 100}% - 2px)"
          ></div>
        {/each}
      </div>
    {/each}
  </div>
</div>
