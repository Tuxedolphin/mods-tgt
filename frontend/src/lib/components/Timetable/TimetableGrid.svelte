<script lang="ts">
  import { untrack } from "svelte";
  import { MediaQuery, SvelteSet } from "svelte/reactivity";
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
    moduleColours,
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
      colours: moduleColours(timetables),
    }),
  );
  const hours = $derived(visibleHours(lessons));
  const dayCount = $derived(visibleDays(lessons));

  // A phone shows one day at a time, like a calendar app's day view: a week squeezed into 390px
  // leaves every lesson unreadable, and scrolling sideways hides the clashes people look for
  const phone = new MediaQuery("max-width: 767px", false);
  const today = new Date().getDay() - 1;
  let chosenDay = $state(today >= 0 && today < 6 ? today : 0);
  const shownDays = $derived(
    phone.current
      ? [Math.min(chosenDay, dayCount - 1)]
      : Array.from({ length: dayCount }, (_, day) => day),
  );
  const days = $derived(
    shownDays.map((day) => ({
      day,
      placements: layoutDay(
        lessons.filter((l) => l.day === day),
        (l) => l,
      ),
    })),
  );
  const lessonsOn = (day: number) => lessons.some((l) => l.day === day);

  // A day with a big clash gets more room so its lessons stay readable; capped so quiet days stay usable.
  // Screens too narrow for that minimum scroll sideways rather than squeeze lessons below it
  // Fits a seven-character code at the 8px floor LessonBlock scales down to; longer codes wrap
  const MIN_LESSON_REM = 3.25;
  const MIN_DAY_REM = 4;
  const dayColumns = $derived(
    days.map(({ placements }) => {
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
  <div
    role="alert"
    class="mb-2 alert alert-soft text-sm alert-warning text-base-content"
  >
    <span>
      Couldn't load {failedModules.join(", ")} from NUSMods, so
      {failedModules.length === 1 ? "it isn't" : "they aren't"} shown.
    </span>
    <button class="btn btn-sm" onclick={() => load(moduleCodes)}
      >Try again</button
    >
  </div>
{/if}

<!-- One row whose height doesn't change, so choosing a class doesn't push the grid down -->
<div class="mb-2 flex min-h-8 flex-wrap items-center gap-x-4 gap-y-2 text-xs">
  {#if $chooseModState.lessonType}
    <div role="status" class="flex flex-1 items-center gap-2">
      <span>
        Choose a new {$chooseModState.moduleCode}
        {$chooseModState.lessonType.toLowerCase()} from the faded classes{phone.current
          ? ""
          : ", or press Esc"}.
      </span>
      <button type="button" class="btn btn-xs" onclick={stopChoosing}
        >Cancel</button
      >
    </div>
  {:else if people.length > 1}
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
            : 'btn-ghost text-base-content/60 line-through'} gap-1.5 rounded-full pl-0.5"
          aria-pressed={shown}
          title="{shown ? 'Hide' : 'Show'} {personName(person)}'s lessons"
          onclick={() => toggle(person.userId)}
        >
          <!-- The same initial as the badges on lessons, so the two are easy to match up -->
          <span
            class="grid size-4 place-items-center rounded-full text-[9px] font-bold text-neutral-900 ring-1 ring-neutral-900/30 {shown
              ? (person.colour ?? default_colour_fallback)
              : 'bg-transparent'}"
            aria-hidden="true"
            >{(person.username ?? person.handle ?? "?")
              .charAt(0)
              .toUpperCase()}</span
          >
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
  {/if}
</div>

{#if phone.current}
  <div class="join mb-2 flex w-full" role="group" aria-label="Day">
    {#each { length: dayCount }, day (day)}
      <button
        type="button"
        class="btn join-item flex-1 btn-sm {shownDays[0] === day
          ? 'btn-active btn-primary'
          : ''}"
        aria-pressed={shownDays[0] === day}
        onclick={() => (chosenDay = day)}
      >
        {dayName(day)}
        {#if lessonsOn(day) && shownDays[0] !== day}
          <span
            class="size-1.5 rounded-full bg-current opacity-60"
            aria-hidden="true"
          ></span>
        {/if}
      </button>
    {/each}
  </div>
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
      {#each days as { day } (day)}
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
            class="absolute right-1 pt-0.5 text-base-content/80"
            style:top="{(i / (hours.end - hours.start)) * 100}%"
            >{hourLabel(hours.start + i)}</span
          >
        {/each}
      </div>

      {#each days as { day, placements }, column (day)}
        <!-- Clicking empty space cancels a lesson change; Esc does the same from the keyboard -->
        <!-- svelte-ignore a11y_click_events_have_key_events -->
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <div
          class="relative border-l border-base-300 {column === days.length - 1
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
