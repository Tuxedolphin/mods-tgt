<script lang="ts">
  import { get } from "svelte/store";
  import {
    chooseModState,
    currentlySelectedMods,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import type { Placement } from "$lib/timetable/layout";
  import type { GridLesson } from "$lib/timetable/week";
  import { modifyModEntry } from "$lib/utils/format_db_information";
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

  const ownerName = $derived(
    lesson.owner?.userId === $currentUserInformation.userId
      ? "You"
      : (lesson.owner?.username ?? lesson.owner?.handle ?? ""),
  );
  const time = (minutes: number) =>
    `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
  const description = $derived(
    [
      `${lesson.moduleCode} ${lesson.moduleName}`.trim(),
      `${lesson.lesson.lessonType} ${lesson.lesson.classNo}`,
      `${time(lesson.start)}–${time(lesson.end)}`,
      lesson.lesson.venue,
      ownerName,
      lesson.isChoice ? "click to switch to this class" : "",
    ]
      .filter(Boolean)
      .join(" · "),
  );

  // NUSMods' short forms, so lesson types fit in narrow columns
  const SHORT_TYPES: Record<string, string> = {
    Lecture: "LEC",
    Tutorial: "TUT",
    Laboratory: "LAB",
    Recitation: "REC",
    "Sectional Teaching": "SEC",
    "Seminar-Style Module Class": "SEM",
    "Design Lecture": "DLEC",
    "Packaged Lecture": "PLEC",
    "Packaged Tutorial": "PTUT",
    "Tutorial Type 2": "TUT2",
    "Tutorial Type 3": "TUT3",
    Workshop: "WS",
    "Mini-Project": "PROJ",
  };

  function resetChoice() {
    $chooseModState = {
      classNo: "",
      colour: "",
      lessonType: "",
      moduleCode: "",
      selectedTimetableId: "",
    };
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
  class="@container absolute p-px text-left disabled:cursor-default"
  style:top="{top}%"
  style:height="{height}%"
  style:left="{left}%"
  style:width="{width}%"
  disabled={!canEdit}
  title={description}
  aria-label={description}
  {onclick}
>
  <div
    class="h-full w-full overflow-hidden rounded border px-1 py-0.5 leading-tight text-neutral-900 {lesson.colour}
    {lesson.isChoice
      ? 'border-dashed border-neutral-900/60 opacity-50 hover:opacity-90'
      : 'border-black/10'}"
  >
    <div class="flex items-start justify-between gap-0.5">
      <span class="truncate text-[10px] font-semibold @[5rem]:text-xs"
        >{lesson.moduleCode}</span
      >
      {#if showOwner && lesson.owner}
        <span
          class="hidden size-4 shrink-0 place-items-center rounded-full text-[9px] font-bold ring-1 ring-neutral-900/30 @[3.5rem]:grid {lesson
            .owner.colour ?? default_colour_fallback}"
          aria-hidden="true"
          >{(lesson.owner.username ?? lesson.owner.handle ?? "?")
            .charAt(0)
            .toUpperCase()}</span
        >
      {/if}
    </div>
    <div class="truncate text-[10px]">
      {SHORT_TYPES[lesson.lesson.lessonType] ?? lesson.lesson.lessonType}
      {lesson.lesson.classNo}
    </div>
    <div class="hidden truncate text-[10px] opacity-70 @[5rem]:block">
      {lesson.lesson.venue}
    </div>
  </div>
</button>
