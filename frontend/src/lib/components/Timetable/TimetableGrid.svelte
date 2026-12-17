<script lang="ts">
  import { untrack } from "svelte";
  import { MediaQuery, SvelteSet } from "svelte/reactivity";
  import {
    chooseModState,
    NO_CHOICE,
    currentUserInformation,
    grid_colour_mode,
  } from "$lib/shared/shared.svelte";
  import { displayName } from "$lib/utils/formatting_utils";
  import SegmentedControl from "$lib/components/SegmentedControl.svelte";
  import BlobHuddle from "$lib/components/Profile/BlobHuddle.svelte";
  import PersonBlob from "$lib/components/Profile/PersonBlob.svelte";
  import { layoutDay } from "$lib/timetable/layout";
  import { getRoomView } from "$lib/timetable/room_context";
  import {
    buildLessons,
    HOUR_HEIGHT_REM,
    lunchesTogether,
    MIN_LESSON_REM,
    visibleDays,
    visibleHours,
    type ColourMode,
  } from "$lib/timetable/week";
  import type { TimetableDetailedResponse } from "$lib/types/db_raw_types";
  import type { Module } from "$lib/types/modules";
  import { loadModules } from "$lib/utils/fetch_from_cache";
  import LessonBlock from "./LessonBlock.svelte";
  import TimetableSkeleton from "./TimetableSkeleton.svelte";

  interface TimetableGridProps {
    timetables: TimetableDetailedResponse[];
    acadYear: string;
    semester: number;
    timetable_name: string;
  }
  const { timetables, acadYear, semester, timetable_name }: TimetableGridProps =
    $props();

  const room = getRoomView();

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
    displayName(p, $currentUserInformation.userId);
  function toggle(userId: string) {
    if (hiddenUsers.has(userId)) hiddenUsers.delete(userId);
    else hiddenUsers.add(userId);
  }

  const visibleTimetables = $derived(
    timetables.filter((t) => !hiddenUsers.has(t.profile.userId)),
  );
  const sharedView = $derived(visibleTimetables.length > 1);
  const COLOUR_MODES = [
    { value: "module", label: "Module" },
    { value: "person", label: "Person" },
  ] as const;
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
      colours: room.colours,
    }),
  );
  const hours = $derived(visibleHours(lessons));
  const dayCount = $derived(visibleDays(lessons));

  // Only claimed when it's certain: everyone has a timetable, every lesson loaded, nothing mid-change
  const lunches = $derived(
    sharedView &&
      !loadingModules &&
      failedModules.length === 0 &&
      !$chooseModState.lessonType &&
      visibleTimetables.every((t) => t.metaData.length > 0)
      ? lunchesTogether(lessons)
      : new Map<number, { start: number; end: number }>(),
  );

  // A phone shows one day at a time, like a calendar app's day view: a week squeezed into 390px
  // leaves every lesson unreadable, and scrolling sideways hides the clashes people look for
  const phone = new MediaQuery("max-width: 767px", false);
  const today = new Date().getDay() - 1;
  let chosenDay = $state(today >= 0 && today < 6 ? today : 0);
  const phoneDay = $derived(Math.min(chosenDay, dayCount - 1));
  const shownDays = $derived(
    phone.current
      ? [phoneDay]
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
  const MIN_DAY_REM = 4;
  const dayColumns = $derived(
    days.map(({ placements }) => {
      const columns = Math.max(1, ...placements.map((p) => p.columns));
      const share = Math.min(Math.max(1, columns / 2), 3);
      const min = Math.max(MIN_DAY_REM, columns * MIN_LESSON_REM);
      return `minmax(${min}rem, ${share}fr)`;
    }),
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

<!-- One row whose height doesn't change, so choosing a class doesn't push the grid down -->
<div
  class="mb-2 flex min-h-8 items-center gap-2 text-xs max-md:flex-col max-md:items-stretch"
>
  {#if $chooseModState.lessonType}
    <div role="status" class="flex flex-1 items-center gap-2">
      <span>
        Choose a new {$chooseModState.moduleCode}
        {$chooseModState.lessonType.toLowerCase()} from the faded classes{phone.current
          ? ""
          : ", or press Esc"}.
      </span>
      <button type="button" class="btn btn-sm" onclick={stopChoosing}
        >Cancel</button
      >
    </div>
  {:else if people.length > 1}
    <div
      class="flex min-w-0 flex-1 [scrollbar-width:thin] items-center gap-1.5 overflow-x-auto p-0.5 *:shrink-0"
      role="group"
      aria-label="Show lessons for"
    >
      {#each people as person (person.userId)}
        {@const shown = !hiddenUsers.has(person.userId)}
        <button
          type="button"
          class="btn gap-1 bg-transparent btn-ghost px-1 btn-sm {shown
            ? ''
            : 'text-base-content/80 line-through'}"
          aria-pressed={shown}
          title="{shown ? 'Hide' : 'Show'} {personName(person)}'s lessons"
          onclick={() => toggle(person.userId)}
        >
          <PersonBlob profile={person} asleep={!shown} class="size-7" />
          {personName(person)}
        </button>
      {/each}
      {#if hiddenUsers.size > 0}
        <button
          type="button"
          class="btn btn-ghost px-1.5 btn-sm"
          onclick={() => hiddenUsers.clear()}>Show everyone</button
        >
      {/if}
    </div>
    {#if sharedView}
      <div class="ml-auto flex shrink-0 items-center gap-2">
        <span class="text-base-content/80">Colour by</span>
        <SegmentedControl
          label="Colour lessons by"
          options={COLOUR_MODES}
          value={colourMode}
          onchange={(mode) => (colourChoice = mode)}
        />
      </div>
    {/if}
  {/if}
</div>

{#if phone.current}
  <SegmentedControl
    class="mb-2 h-10"
    label="Day"
    options={Array.from({ length: dayCount }, (_, day) => ({
      value: day,
      label: dayName(day),
      marked: lessonsOn(day),
    }))}
    value={phoneDay}
    onchange={(day) => (chosenDay = day)}
  />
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
      <!-- A phone's day picker already names the day -->
      {#if !phone.current}
        <div class="sticky left-0 z-10 bg-base-100"></div>
        {#each days as { day } (day)}
          <div
            class="flex h-7 items-center justify-center bg-base-200 font-display text-sm font-medium"
          >
            {dayName(day)}
          </div>
        {/each}
      {/if}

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
        {@const lunch = lunches.get(day)}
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
              class="pointer-events-none absolute inset-x-0 border-t border-base-300"
              style:top="{(i / (hours.end - hours.start)) * 100}%"
              style:height="{100 / (hours.end - hours.start)}%"
            ></div>
          {/each}
          {#if lunch}
            <div
              class="pointer-events-none absolute inset-x-0 flex flex-col items-center justify-center gap-0.5 px-1 text-center font-display text-base-content"
              style:top="{((lunch.start / 60 - hours.start) /
                (hours.end - hours.start)) *
                100}%"
              style:height="{((lunch.end - lunch.start) /
                60 /
                (hours.end - hours.start)) *
                100}%"
            >
              <BlobHuddle
                profiles={visibleTimetables.map((t) => t.profile)}
                size={1.5}
              />
              Lunch together?
            </div>
          {/if}
          {#each placements as placement (placement.item.key)}
            <LessonBlock
              {placement}
              {hours}
              canEdit={room.canEdit}
              showOwner={sharedView}
              {timetable_name}
            />
          {/each}
        </div>
      {/each}
    </div>
  </div>
{/if}
