<script lang="ts">
  import { ArrowRightLeft, TriangleAlert } from "@lucide/svelte";
  import { get } from "svelte/store";
  import {
    chooseModState,
    NO_CHOICE,
    currentUserInformation,
  } from "#lib/shared/shared.svelte.js";
  import type { Placement } from "#lib/timetable/layout.js";
  import {
    BLOCK_PADDING_PX,
    CODE_GLYPH_EM,
    CODE_MAX_PX,
    CODE_MIN_PX,
    clock,
    type GridLesson,
  } from "#lib/timetable/week.js";
  import { saveModules, withClass } from "#lib/timetable/modules.js";
  import { LESSON_TYPE_ABBREV } from "#lib/utils/nusmods_parser.js";
  import { displayName } from "#lib/utils/formatting_utils.js";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";

  interface LessonBlockProps {
    placement: Placement<GridLesson>;
    hours: { start: number; end: number };
    canEdit: boolean;
    showOwner: boolean;
    timetable_name: string;
    /** Kept times this class runs into. */
    runsInto?: readonly string[];
    /** A suggestion being tried out puts this class here. */
    moved?: boolean;
  }
  const {
    placement,
    hours,
    canEdit,
    showOwner,
    timetable_name,
    runsInto = [],
    moved = false,
  }: LessonBlockProps = $props();

  const lesson = $derived(placement.item);
  const dayMinutes = $derived((hours.end - hours.start) * 60);
  const top = $derived(((lesson.start - hours.start * 60) / dayMinutes) * 100);
  const height = $derived(((lesson.end - lesson.start) / dayMinutes) * 100);
  const left = $derived((placement.column / placement.columns) * 100);
  const width = $derived((placement.span / placement.columns) * 100);

  const MAX_BADGES = 3;
  const ownerNames = $derived(
    lesson.owners
      .map((o) => displayName(o.profile, $currentUserInformation.userId, ""))
      .filter(Boolean),
  );
  const codeParts = $derived(
    /^([A-Z]+\d+)([A-Z]+)$/.exec(lesson.moduleCode)?.slice(1) ?? [
      lesson.moduleCode,
    ],
  );
  const description = $derived(
    [
      `${lesson.moduleCode} ${lesson.moduleName}`.trim(),
      `${lesson.lesson.lessonType} ${lesson.lesson.classNo}`,
      `${clock(lesson.start)}–${clock(lesson.end)}`,
      lesson.lesson.venue,
      ownerNames.join(", "),
      runsInto.length > 0 ? `runs into ${runsInto.join(", ")}` : "",
      moved ? "suggested class" : "",
      lesson.isChoice ? "click to switch to this class" : "",
    ]
      .filter(Boolean)
      .join(" · "),
  );

  function resetChoice() {
    chooseModState.set(NO_CHOICE);
  }

  async function onclick() {
    // Read on click rather than subscribed, so starting a choice doesn't touch every block
    const choosing = get(chooseModState);
    if (!choosing.lessonType) {
      chooseModState.set({
        lessonType: lesson.lesson.lessonType,
        moduleCode: lesson.moduleCode,
        classNo: lesson.lesson.classNo,
        colour: lesson.colour,
        selectedTimetableId: lesson.timetableId,
      });
      return;
    }

    if (!lesson.isChoice) {
      resetChoice();
      return;
    }

    resetChoice();
    await saveModules(lesson.timetableId, timetable_name, (metaData) =>
      withClass(
        metaData,
        lesson.moduleCode,
        lesson.lesson.lessonType,
        lesson.lesson.classNo,
      ),
    );
  }
</script>

<button
  type="button"
  class="group @container absolute rounded-lg p-px text-left focus-visible:z-10 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-base-content disabled:cursor-default"
  style:top="{top}%"
  style:height="{height}%"
  style:left="{left}%"
  style:width="{width}%"
  disabled={!canEdit}
  title={description}
  aria-label={description}
  {onclick}
>
  <!-- A class to switch to fades only its colour, so its text keeps full contrast -->
  <div
    class="relative isolate flex h-full w-full flex-col overflow-hidden rounded-lg border-[1.5px] border-ink px-1 py-0.5 leading-tight text-ink {moved
      ? 'inset-ring-2 inset-ring-ink'
      : ''} {lesson.isChoice ? 'border-dashed bg-white' : lesson.colour}"
  >
    {#if lesson.isChoice}
      <span
        class="absolute inset-0 -z-10 opacity-40 transition-opacity group-hover:opacity-80 {lesson.colour}"
        aria-hidden="true"
      ></span>
    {/if}
    <!-- Scaled to fit the column on one line. "CS21…" can't be told apart from its neighbours, so a
         code still too long wraps, before its letter suffix where it has one -->
    <span
      class="line-clamp-2 shrink-0 font-display font-medium wrap-anywhere"
      style:font-size="clamp({CODE_MIN_PX}px, calc((100cqw - {BLOCK_PADDING_PX}px)
      / {lesson.moduleCode.length * CODE_GLYPH_EM}), {CODE_MAX_PX}px)"
      >{codeParts[0]}{#if codeParts[1]}<wbr />{codeParts[1]}{/if}</span
    >
    <span class="truncate text-[11px]">
      {LESSON_TYPE_ABBREV[lesson.lesson.lessonType] ?? lesson.lesson.lessonType}
      {lesson.lesson.classNo}
    </span>
    <span class="hidden truncate text-[11px] @[5rem]:block">
      {lesson.lesson.venue}
    </span>
    {#if moved || runsInto.length > 0}
      <span
        class="absolute right-0.5 bottom-0.5 flex gap-0.5 rounded-full bg-white p-0.5"
        aria-hidden="true"
      >
        {#if moved}<ArrowRightLeft size={12} strokeWidth={2.5} />{/if}
        {#if runsInto.length > 0}<TriangleAlert
            size={12}
            strokeWidth={2.5}
          />{/if}
      </span>
    {/if}
    {#if showOwner}
      <span class="mt-auto hidden shrink-0 items-end @[2.25rem]:flex">
        <BlobHuddle
          profiles={lesson.owners.slice(0, MAX_BADGES).map((o) => o.profile)}
          size={1.375}
        />
        {#if lesson.owners.length > MAX_BADGES}
          <span class="shrink-0 font-display text-[10px] font-medium"
            >+{lesson.owners.length - MAX_BADGES}</span
          >
        {/if}
      </span>
    {/if}
  </div>
</button>
