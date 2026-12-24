<script lang="ts">
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import type { Profile } from "#lib/types/db_raw_types.js";

  const person = (
    userId: string,
    username: string,
    colour: string,
  ): Profile => ({
    userId,
    username,
    colour,
    handle: null,
    avatarUrl: null,
    defaultTheme: null,
  });
  // The ids only decide the shape of each character
  const MEI = person("a", "Mei", "bg-pink-400");
  const RAJ = person("b", "Raj", "bg-sky-400");
  const BOTH = [MEI, RAJ];

  /** Rows are hours from 10:00. */
  const CLASSES = [
    { code: "CS2030S", kind: "LEC 1", day: 1, from: 1, hours: 2, who: BOTH },
    { code: "MA1521", kind: "TUT 4", day: 1, from: 4, hours: 1, who: [RAJ] },
    { code: "GEA1000", kind: "TUT 12", day: 2, from: 1, hours: 2, who: [MEI] },
    { code: "CS2030S", kind: "LAB 3", day: 2, from: 4, hours: 1, who: BOTH },
    { code: "IS1108", kind: "LEC 1", day: 3, from: 1, hours: 1, who: [RAJ] },
    { code: "MA1521", kind: "LEC 2", day: 3, from: 3, hours: 2, who: BOTH },
  ];
  const DAYS = ["Mon", "Tue", "Wed"];
</script>

<div
  role="img"
  aria-label="Part of a week shared by two friends, Mei and Raj: three classes together, and lunch free on Monday"
  class="overflow-hidden rounded-box border-[1.5px] border-ink bg-paper text-left text-xs text-ink"
>
  <div
    class="grid grid-cols-3 bg-primary text-center font-display text-sm font-medium"
  >
    {#each DAYS as day (day)}<div class="py-0.5">{day}</div>{/each}
  </div>
  <div class="grid h-60 grid-cols-3 grid-rows-4 gap-0.5 p-0.5">
    {#each CLASSES as { code, kind, day, from, hours, who } (code + kind)}
      <div
        class="flex min-h-0 flex-col justify-between overflow-hidden rounded-lg border-[1.5px] border-ink px-1.5 py-0.5 leading-tight {who.length >
        1
          ? 'bg-together'
          : who[0].colour}"
        style="grid-column: {day}; grid-row: {from} / span {hours}"
      >
        <div>
          <div class="font-display font-medium">{code}</div>
          <div class="text-[11px]">{kind}</div>
        </div>
        <BlobHuddle profiles={who} size={hours > 1 ? 2 : 1.375} />
      </div>
    {/each}
    <div
      class="flex flex-col items-center justify-center font-display"
      style="grid-column: 1; grid-row: 3"
    >
      <BlobHuddle profiles={BOTH} size={1.75} />
      Lunch together?
    </div>
  </div>
</div>
