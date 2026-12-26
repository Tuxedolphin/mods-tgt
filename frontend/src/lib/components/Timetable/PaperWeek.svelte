<script lang="ts">
  import PersonBlob from "#lib/components/Profile/PersonBlob.svelte";
  import { layoutDay } from "#lib/timetable/layout.js";
  import { moduleCodesOf } from "#lib/timetable/modules.js";
  import { buildLessons, withDistinctColours } from "#lib/timetable/week.js";
  import type { TimetableDetailedResponse } from "#lib/types/db_raw_types.js";
  import { loadModules } from "#lib/utils/fetch_from_cache.js";
  import { cssColour } from "#lib/utils/formatting_utils.js";

  /** A timetable as the logo draws one: marks on a folded sheet, held up by the people in it. */
  const { timetables }: { timetables: TimetableDetailedResponse[] } = $props();

  const WIDTH = 200;
  const FOLD = 7;
  const EDGE = 10;
  const PAPER = { top: 34, bottom: 122 };
  const BLOB = 46;
  const MAX_BLOBS = 4;
  const FIRST_HOUR = 8;
  const LAST_HOUR = 20;

  const people = $derived(
    withDistinctColours(timetables).map((t) => t.profile),
  );
  const holders = $derived(people.slice(0, MAX_BLOBS));
  // Close enough together to read as a huddle, however many there are
  const step = $derived(Math.min(BLOB, 150 / Math.max(1, holders.length)));
  const blobX = (i: number) =>
    WIDTH / 2 + (i - (holders.length - 1) / 2) * step - BLOB / 2;

  /** How far the sheet dips at this point, being folded down the middle. */
  const dip = (x: number) =>
    FOLD * (1 - Math.abs(x - WIDTH / 2) / (WIDTH / 2 - EDGE));

  const codes = $derived(moduleCodesOf(timetables.flatMap((t) => t.metaData)));
  const acadYear = $derived(timetables[0].academicYear);
  const loading = $derived(
    loadModules(codes.split(",").filter(Boolean), acadYear),
  );

  /** Marks to show until the classes are in, as [day, row], so the sheet doesn't pass for an empty one. */
  const PENDING = [
    [0, 0],
    [0, 2],
    [1, 1],
    [2, 0],
    [2, 2],
    [3, 1],
    [4, 0],
    [4, 2],
  ] as const;

  const DAY_WIDTH = (WIDTH - 2 * EDGE - 12) / 5;
  const HOUR_HEIGHT =
    (PAPER.bottom - PAPER.top - 14) / (LAST_HOUR - FIRST_HOUR);

  function marks({ modules }: Awaited<ReturnType<typeof loadModules>>) {
    const lessons = buildLessons({
      timetables,
      modules,
      semester: timetables[0].semester,
      colourMode: "module",
    });
    return [0, 1, 2, 3, 4].flatMap((day) =>
      layoutDay(
        lessons.filter((l) => l.day === day),
        (l) => l,
      ).map(({ item, column, columns, span }) => {
        const x =
          EDGE + 6 + day * DAY_WIDTH + (column / columns) * DAY_WIDTH + 1;
        const width = (span / columns) * DAY_WIDTH - 2;
        const from = Math.max(item.start / 60, FIRST_HOUR);
        const to = Math.min(item.end / 60, LAST_HOUR);
        return {
          key: item.key,
          colour: cssColour(item.colour),
          x,
          y:
            PAPER.top +
            7 +
            dip(x + width / 2) +
            (from - FIRST_HOUR) * HOUR_HEIGHT,
          width: Math.max(1.5, width),
          height: Math.max(3, (to - from) * HOUR_HEIGHT - 1.5),
        };
      }),
    );
  }
</script>

<svg viewBox="0 0 {WIDTH} 132" class="w-full" aria-hidden="true">
  <g class="transition-transform motion-safe:group-hover:-translate-y-1">
    {#each holders as profile, i (i)}
      <PersonBlob
        {profile}
        detailed
        initial={false}
        x={blobX(i)}
        y={5}
        width={BLOB}
        height={BLOB}
      />
    {/each}
  </g>
  <g
    class="stroke-ink"
    stroke-width="1.8"
    stroke-linejoin="round"
    stroke-linecap="round"
  >
    <path
      class="fill-paper"
      d="M{EDGE} {PAPER.top}L{WIDTH / 2} {PAPER.top + FOLD}L{WIDTH -
        EDGE} {PAPER.top}V{PAPER.bottom}L{WIDTH / 2} {PAPER.bottom +
        FOLD}L{EDGE} {PAPER.bottom}Z"
    />
    <path
      d="M{WIDTH / 2} {PAPER.top + FOLD}V{PAPER.bottom + FOLD}"
      stroke-width="1"
      stroke-opacity="0.25"
    />
    {#each holders as profile, i (i)}
      {#each [9, BLOB - 9] as reach (reach)}
        {@const x = blobX(i) + reach}
        <ellipse
          cx={x}
          cy={PAPER.top + dip(x) + 1}
          rx="3"
          ry="3.8"
          fill={cssColour(profile.colour)}
          stroke-width="1.5"
        />
      {/each}
    {/each}
  </g>
  {#await loading}
    {#if codes}
      <g class="animate-pulse fill-ink/15">
        {#each PENDING as [day, row], i (i)}
          {@const x = EDGE + 7 + day * DAY_WIDTH}
          <rect
            {x}
            y={PAPER.top + 9 + dip(x + DAY_WIDTH / 2) + row * 24}
            width={DAY_WIDTH - 2}
            height="16"
            rx="2.5"
          />
        {/each}
      </g>
    {/if}
  {:then loaded}
    {#each marks(loaded) as { key, colour, ...box } (key)}
      <rect {...box} rx="2.5" fill={colour} />
    {/each}
  {/await}
</svg>
