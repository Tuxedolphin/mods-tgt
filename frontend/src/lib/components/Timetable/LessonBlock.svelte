<script lang="ts">
  import { get } from "svelte/store";
  import {
    chooseModState,
    NO_CHOICE,
    currentlySelectedMods,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import type { Placement } from "$lib/timetable/layout";
  import { SHARED_LESSON_COLOUR, type GridLesson } from "$lib/timetable/week";
  import type { Profile } from "$lib/types/db_raw_types";
  import { modifyModEntry } from "$lib/utils/format_db_information";
  import { LESSON_TYPE_ABBREV } from "$lib/utils/nusmods_parser";
  import { default_colour_fallback } from "$lib/utils/formatting_utils";

  interface LessonBlockProps {
    placement: Placement<GridLesson>;
    hours: { start: number; end: number };
    canEdit: boolean;
    showOwner: boolean;
    acadYear: string;
    semester: number;
    timetable_name: string;
  }
  const {
    placement,
    hours,
    canEdit,
    showOwner,
    acadYear,
    semester,
    timetable_name,
  }: LessonBlockProps = $props();

  const lesson = $derived(placement.item);
  const dayMinutes = $derived((hours.end - hours.start) * 60);
  const top = $derived(((lesson.start - hours.start * 60) / dayMinutes) * 100);
  const height = $derived(((lesson.end - lesson.start) / dayMinutes) * 100);
  const left = $derived((placement.column / placement.columns) * 100);
  const width = $derived((placement.span / placement.columns) * 100);

  const MAX_BADGES = 3;
  const nameOf = (profile: Profile) =>
    profile.userId === $currentUserInformation.userId
      ? "You"
      : (profile.username ?? profile.handle ?? "");
  const ownerNames = $derived(
    lesson.owners.map((o) => nameOf(o.profile)).filter(Boolean),
  );
  const time = (minutes: number) =>
    `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
  const codeParts = $derived(
    /^([A-Z]+\d+)([A-Z]+)$/.exec(lesson.moduleCode)?.slice(1) ?? [
      lesson.moduleCode,
    ],
  );
  const description = $derived(
    [
      `${lesson.moduleCode} ${lesson.moduleName}`.trim(),
      `${lesson.lesson.lessonType} ${lesson.lesson.classNo}`,
      `${time(lesson.start)}–${time(lesson.end)}`,
      lesson.lesson.venue,
      ownerNames.join(", "),
      lesson.isChoice ? "click to switch to this class" : "",
    ]
      .filter(Boolean)
      .join(" · "),
  );

  function resetChoice() {
    $chooseModState = NO_CHOICE;
  }

  async function onclick() {
    const choosing = $chooseModState;
    if (!choosing.lessonType) {
      $chooseModState = {
        lessonType: lesson.lesson.lessonType,
        moduleCode: lesson.moduleCode,
        classNo: lesson.lesson.classNo,
        colour: lesson.colour,
        selectedTimetableId: lesson.timetableId,
      };
      return;
    }

    if (!lesson.isChoice) {
      resetChoice();
      return;
    }

    currentlySelectedMods.set(
      modifyModEntry(
        $currentlySelectedMods,
        acadYear,
        semester,
        lesson.timetableId,
        lesson.moduleCode,
        lesson.lesson.lessonType,
        lesson.lesson.classNo,
        choosing,
      ),
    );
    resetChoice();

    const metaData = get(currentlySelectedMods).find(
      (t) => t.id === lesson.timetableId,
    )?.metaData;
    await roomHub.edit("UpdateTimetable", lesson.timetableId, {
      Name: timetable_name,
      MetaData: metaData,
    });
  }
</script>

<button
  type="button"
  class="group @container absolute rounded p-px text-left focus-visible:z-10 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-base-content disabled:cursor-default"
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
    class="relative isolate flex h-full w-full flex-col overflow-hidden rounded border px-1 py-0.5 leading-tight text-neutral-900 {lesson.isChoice
      ? 'border-dashed border-neutral-900/60 bg-white'
      : `border-black/10 ${lesson.colour}`}"
  >
    {#if lesson.isChoice}
      <span
        class="absolute inset-0 -z-10 opacity-40 transition-opacity group-hover:opacity-80 {lesson.colour}"
        aria-hidden="true"
      ></span>
    {/if}
    {#if lesson.colour === SHARED_LESSON_COLOUR}
      <span class="-mx-1 -mt-0.5 mb-0.5 flex h-1 shrink-0" aria-hidden="true">
        {#each lesson.owners as { profile } (profile.userId)}
          <span class="flex-1 {profile.colour ?? default_colour_fallback}"
          ></span>
        {/each}
      </span>
    {/if}
    <!-- Scaled to the column and the code's length so it fits on one line (0.72em is the widest
         semibold character measured). "CS21…" can't be told apart from its neighbours, so a code
         still too long wraps, before its letter suffix where it has one -->
    <span
      class="line-clamp-2 shrink-0 font-semibold wrap-anywhere"
      style:font-size="clamp(8px, calc((100cqw - 0.75rem) / {lesson.moduleCode
        .length * 0.72}), 12px)"
      >{codeParts[0]}{#if codeParts[1]}<wbr />{codeParts[1]}{/if}</span
    >
    <span class="truncate text-[10px]">
      {LESSON_TYPE_ABBREV[lesson.lesson.lessonType] ?? lesson.lesson.lessonType}
      {lesson.lesson.classNo}
    </span>
    <span class="hidden truncate text-[10px] text-neutral-900/85 @[5rem]:block">
      {lesson.lesson.venue}
    </span>
    {#if showOwner}
      <span
        class="mt-auto hidden -space-x-1 pt-0.5 @[2.25rem]:flex"
        aria-hidden="true"
      >
        {#each lesson.owners.slice(0, MAX_BADGES) as { profile } (profile.userId)}
          <span
            class="grid size-4 shrink-0 place-items-center rounded-full text-[9px] font-bold ring-1 ring-neutral-900/30 {profile.colour ??
              default_colour_fallback}"
            >{(profile.username ?? profile.handle ?? "?")
              .charAt(0)
              .toUpperCase()}</span
          >
        {/each}
        {#if lesson.owners.length > MAX_BADGES}
          <span
            class="grid size-4 shrink-0 place-items-center rounded-full bg-neutral-900 text-[8px] font-bold text-white"
            >+{lesson.owners.length - MAX_BADGES}</span
          >
        {/if}
      </span>
    {/if}
  </div>
</button>
