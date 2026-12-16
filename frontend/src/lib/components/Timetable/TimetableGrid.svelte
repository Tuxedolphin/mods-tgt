<script lang="ts">
  import { untrack } from "svelte";
  import { SvelteSet } from "svelte/reactivity";
  import {
    chooseModState,
    NO_CHOICE,
    currentUserInformation,
    grid_colour_mode,
  } from "$lib/shared/shared.svelte";
  import { default_colour_fallback } from "$lib/utils/formatting_utils";
  import { layoutDay } from "$lib/timetable/layout";
  import { canEditRoom } from "$lib/timetable/permissions";
  import {
    buildLessons,
    visibleDays,
    visibleHours,
    type ColourMode,
  } from "$lib/timetable/week";
  import type {
    RoomProfile,
    RoomVisibility,
    TimetableDetailedResponse,
  } from "$lib/types/db_raw_types";
  import type { Module } from "$lib/types/modules";
  import { loadModules } from "$lib/utils/fetch_from_cache";
  import LessonBlock from "./LessonBlock.svelte";
  import TimetableSkeleton from "./TimetableSkeleton.svelte";

  interface TimetableGridProps {
    timetables: TimetableDetailedResponse[];
    acadYear: string;
    semester: number;
    timetable_name: string;
    room_profiles: RoomProfile[];
    visibility: RoomVisibility;
  }
  const {
    timetables,
    acadYear,
    semester,
    timetable_name,
    room_profiles,
    visibility,
  }: TimetableGridProps = $props();

  const HOUR_HEIGHT_REM = 4.5;

  // Module details come from NUSMods; reload only when the set of modules changes
  let modules: ReadonlyMap<string, Module> = $state(new Map());
  let failedModules: string[] = $state([]);
  let loadingModules = $state(false);
  const moduleCodes = $derived(
    [...new Set(timetables.flatMap((t) => t.metaData.map((m) => m.moduleCode)))]
      .sort()
      .join(","),
  );

  async function load(codes: string) {
    loadingModules = codes.split(",").some((c) => c && !modules.has(c));
    const result = await loadModules(
      codes.split(",").filter(Boolean),
      acadYear,
    );
    if (codes !== moduleCodes) return;
    modules = result.modules;
    failedModules = result.failed;
    loadingModules = false;
  }

  $effect(() => {
    const codes = moduleCodes;
    untrack(() => void load(codes));
  });

  // Hiding people is how a crowded room stays readable, like toggling calendars in a calendar app
  const hiddenUsers = new SvelteSet<string>();
  const people = $derived(
    timetables
      .map((t) => t.profile)
      .sort(
        (a, b) =>
          Number(b.userId === $currentUserInformation.userId) -
          Number(a.userId === $currentUserInformation.userId),
      ),
  );
  const personName = (p: (typeof people)[number]) =>
    p.userId === $currentUserInformation.userId
      ? "You"
      : (p.username ?? p.handle ?? "Someone");
  function toggle(userId: string) {
    if (hiddenUsers.has(userId)) hiddenUsers.delete(userId);
    else hiddenUsers.add(userId);
  }

  const visibleTimetables = $derived(
    timetables.filter((t) => !hiddenUsers.has(t.profile.userId)),
  );
  const sharedView = $derived(visibleTimetables.length > 1);
  let colourChoice: ColourMode | null = $state(null);
  // Comparing friends reads best by person; your own timetable reads best by module
  const colourMode: ColourMode = $derived(
    colourChoice ?? (sharedView ? "person" : "module"),
  );

  $effect(() => grid_colour_mode.set(colourMode));

  const lessons = $derived(
    buildLessons({
      timetables: visibleTimetables,
      modules,
      semester,
      colourMode,
      choice: $chooseModState,
      currentUserId: $currentUserInformation.userId,
    }),
  );
  const hours = $derived(visibleHours(lessons));
  const dayCount = $derived(visibleDays(lessons));
  const days = $derived(
    Array.from({ length: dayCount }, (_, day) =>
      layoutDay(
        lessons.filter((l) => l.day === day),
        (l) => l,
      ),
    ),
  );

  // A day with a big clash gets more room so its lessons stay readable; capped so quiet days stay usable
  // Narrow screens scroll sideways instead of squeezing a clash below a readable width
  const MIN_LESSON_REM = 2.75;
  const MIN_DAY_REM = 4;
  const dayColumns = $derived(
    days.map((placements) => {
      const columns = Math.max(1, ...placements.map((p) => p.columns));
      const share = Math.min(Math.max(1, columns / 2), 3);
      const min = Math.max(MIN_DAY_REM, columns * MIN_LESSON_REM);
      return `minmax(${min}rem, ${share}fr)`;
    }),
  );

  const canEdit = $derived(
    canEditRoom(visibility, room_profiles, $currentUserInformation.userId),
  );

  const weekdayFormat = new Intl.DateTimeFormat(undefined, {
    weekday: "short",
  });
  // 26 Jan 2026 was a Monday; only the localised weekday name is used
  const dayName = (day: number) =>
    weekdayFormat.format(new Date(2026, 0, 26 + day));
  const hourLabel = (hour: number) => `${String(hour).padStart(2, "0")}:00`;

  function stopChoosing() {
    if (!$chooseModState.lessonType) return;
    $chooseModState = NO_CHOICE;
  }
</script>

<svelte:window onkeydown={(e) => e.key === "Escape" && stopChoosing()} />

{#if failedModules.length > 0}
  <div role="alert" class="mb-2 alert alert-soft text-sm alert-warning">
    <span>
      Couldn't load {failedModules.join(", ")} from NUSMods, so
      {failedModules.length === 1 ? "it isn't" : "they aren't"} shown.
    </span>
    <button class="btn btn-sm" onclick={() => load(moduleCodes)}
      >Try again</button
    >
  </div>
{/if}

{#if people.length > 1}
  <div class="mb-2 flex flex-wrap items-center gap-x-4 gap-y-2 text-xs">
    <div
      class="flex flex-wrap items-center gap-1.5"
      role="group"
      aria-label="Show lessons for"
    >
      {#each people as person (person.userId)}
        {@const shown = !hiddenUsers.has(person.userId)}
        <button
          type="button"
          class="btn btn-xs {shown
            ? 'btn-soft'
            : 'btn-ghost text-base-content/60 line-through'} gap-1.5 rounded-full"
          aria-pressed={shown}
          title="{shown ? 'Hide' : 'Show'} {personName(person)}'s lessons"
          onclick={() => toggle(person.userId)}
        >
          <span
            class="size-2.5 rounded-full ring-1 ring-neutral-900/30 {shown
              ? (person.colour ?? default_colour_fallback)
              : 'bg-transparent'}"
            aria-hidden="true"
          ></span>
          {personName(person)}
        </button>
      {/each}
      {#if hiddenUsers.size > 0}
        <button
          type="button"
          class="btn btn-link btn-xs"
          onclick={() => hiddenUsers.clear()}>Show everyone</button
        >
      {/if}
    </div>
    {#if sharedView}
      <div class="ml-auto flex items-center gap-2">
        <span class="text-base-content/80">Colour by</span>
        <div class="join" role="group" aria-label="Colour lessons by">
          {#each ["module", "person"] as const as mode (mode)}
            <button
              class="btn join-item btn-xs {colourMode === mode
                ? 'btn-active'
                : ''}"
              aria-pressed={colourMode === mode}
              onclick={() => (colourChoice = mode)}
              >{mode === "module" ? "Module" : "Person"}</button
            >
          {/each}
        </div>
      </div>
    {/if}
  </div>
{/if}

{#if $chooseModState.lessonType}
  <p class="mb-2 text-xs" role="status">
    Choose a new {$chooseModState.moduleCode}
    {$chooseModState.lessonType.toLowerCase()} from the faded options, or press Esc
    to cancel.
  </p>
{/if}

{#if loadingModules && modules.size === 0}
  <div role="status" aria-label="Loading lessons">
    <TimetableSkeleton toolbar={false} />
  </div>
{:else}
  <div class="overflow-x-auto overscroll-x-contain">
    <div
      class="grid text-xs"
      style:grid-template-columns="2.5rem {dayColumns.join(' ')}"
    >
      <div class="sticky left-0 z-10 bg-base-100"></div>
      {#each { length: dayCount }, day (day)}
        <div class="flex h-6 items-center justify-center bg-base-200">
          {dayName(day)}
        </div>
      {/each}

      <div
        class="sticky left-0 z-10 bg-base-100"
        style:height="{(hours.end - hours.start) * HOUR_HEIGHT_REM}rem"
        aria-hidden="true"
      >
        {#each { length: hours.end - hours.start }, i (i)}
          <span
            class="absolute right-1 -translate-y-1/2 text-base-content/80"
            style:top="{(i / (hours.end - hours.start)) * 100}%"
            >{i === 0 ? "" : hourLabel(hours.start + i)}</span
          >
        {/each}
      </div>

      {#each days as placements, day (day)}
        <!-- Clicking empty space cancels a lesson change; Esc does the same from the keyboard -->
        <!-- svelte-ignore a11y_click_events_have_key_events -->
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <div
          class="relative border-l border-base-300 {day === dayCount - 1
            ? 'border-r'
            : ''} border-b"
          onclick={(e) => e.target === e.currentTarget && stopChoosing()}
        >
          {#each { length: hours.end - hours.start }, i (i)}
            <div
              class="pointer-events-none absolute inset-x-0 border-t border-base-300 {i %
                2 ===
              0
                ? 'bg-base-100'
                : 'bg-base-200'}"
              style:top="{(i / (hours.end - hours.start)) * 100}%"
              style:height="{100 / (hours.end - hours.start)}%"
            ></div>
          {/each}
          {#each placements as placement (placement.item.key)}
            <LessonBlock
              {placement}
              {hours}
              {canEdit}
              showOwner={sharedView}
              {acadYear}
              {semester}
              {timetable_name}
            />
          {/each}
        </div>
      {/each}
    </div>
  </div>
{/if}
