<script lang="ts">
  import { TriangleAlert } from "@lucide/svelte";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import { type Crowd, crowdRows } from "#lib/timetable/focus.js";
  import type { Placement } from "#lib/timetable/layout.js";
  import {
    clock,
    type GridLesson,
    HOUR_HEIGHT_REM,
    lessonId,
    WEEKDAYS,
  } from "#lib/timetable/week.js";

  interface CrowdBlockProps {
    placement: Placement<Crowd>;
    /** Its top and height in the day, as CSS. */
    position: string;
    /** Whether a class steps back while another's meetings are being shown. */
    isFaded: (lesson: GridLesson) => boolean;
    /** One of its classes runs into a kept time. */
    runsInto: boolean;
    onpress: (crowd: Crowd, block: HTMLElement) => void;
  }
  const { placement, position, isFaded, runsInto, onpress }: CrowdBlockProps =
    $props();

  const crowd = $derived(placement.item);
  const faded = $derived(crowd.lessons.every(isFaded));
  const ROWS_PER_HOUR = 3;
  const ROW_REM = HOUR_HEIGHT_REM / ROWS_PER_HOUR;
  const list = $derived(crowdRows(crowd, ROWS_PER_HOUR));
  const description = $derived(
    `${crowd.lessons.length} classes you aren't in · ${WEEKDAYS[crowd.day]} ${clock(crowd.start)}–${clock(crowd.end)} · ${[
      ...new Set(crowd.lessons.map((l) => l.moduleCode)),
    ].join(", ")}${runsInto ? " · runs into a time kept free" : ""}`,
  );
</script>

<button
  type="button"
  class="group @container absolute cursor-pointer rounded-lg p-px text-left focus-visible:z-10 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-base-content {faded
    ? 'opacity-35 transition-opacity delay-100'
    : 'transition-opacity'}"
  style={position}
  style:left="{(placement.column / placement.columns) * 100}%"
  style:width="{(placement.span / placement.columns) * 100}%"
  data-lesson={crowd.lessons
    .map((l) => lessonId(l.timetableId, l.moduleCode, l.lesson.lessonType))
    .join("\n")}
  title={description}
  aria-label={description}
  aria-haspopup="dialog"
  onclick={(e) => onpress(crowd, e.currentTarget)}
>
  <span
    class="relative isolate block h-full w-full overflow-hidden rounded-lg border border-base-content/30 bg-base-100 text-base-content"
  >
    <span
      class="absolute inset-0 -z-10 bg-base-content/6 transition-colors group-hover:bg-base-content/12"
      aria-hidden="true"
    ></span>
    {#each list.rows as { lesson, top } (lesson.key)}
      <span
        class="absolute inset-x-1 mt-0.5 flex h-5 items-center gap-1 {!faded &&
        isFaded(lesson)
          ? 'opacity-35 transition-opacity delay-100'
          : 'transition-opacity'}"
        style:top="{top * ROW_REM}rem"
      >
        <span class="hidden shrink-0 @[4.75rem]:block">
          <BlobHuddle
            profiles={lesson.owners.slice(0, 2).map((o) => o.profile)}
            size={1.125}
          />
        </span>
        <span class="truncate font-display text-[11px] font-medium"
          >{lesson.moduleCode}</span
        >
      </span>
    {/each}
    {#if list.more > 0}
      <span
        class="absolute inset-x-1 mt-0.5 flex h-5 items-center text-[11px]"
        style:top="{list.rows.length * ROW_REM}rem"
        >{list.rows.length > 0
          ? `+${list.more} more`
          : `${list.more} classes`}</span
      >
    {/if}
    {#if runsInto}
      <span
        class="absolute right-0.5 bottom-0.5 rounded-full bg-white p-0.5 text-ink"
        aria-hidden="true"
      >
        <TriangleAlert size={12} strokeWidth={2.5} />
      </span>
    {/if}
  </span>
</button>
