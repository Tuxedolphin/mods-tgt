<script lang="ts">
  import { untrack } from "svelte";
  import { MediaQuery, SvelteSet } from "svelte/reactivity";
  import {
    chooseModState,
    NO_CHOICE,
    currentUserInformation,
    grid_colour_mode,
  } from "#lib/shared/shared.svelte.js";
  import { displayName } from "#lib/utils/formatting_utils.js";
  import SegmentedControl from "#lib/components/SegmentedControl.svelte";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import PersonBlob from "#lib/components/Profile/PersonBlob.svelte";
  import { notify } from "#lib/stores/toasts.js";
  import { layoutDay } from "#lib/timetable/layout.js";
  import { slotOf } from "#lib/timetable/slots.js";
  import { movedKey } from "#lib/timetable/better_fit.js";
  import {
    keepFree,
    KEPT_KINDS,
    keptDay,
    keptHours,
    lunchHour,
    overlapping,
  } from "#lib/timetable/kept_times.js";
  import {
    isTaught,
    saveModules,
    withClass,
    withTaughtMeeting,
  } from "#lib/timetable/modules.js";
  import { getRoomView } from "#lib/timetable/room_context.js";
  import {
    buildLessons,
    classId,
    classIdsOf,
    clock,
    HOUR_HEIGHT_REM,
    lunchesTogether,
    MIN_LESSON_REM,
    semesterLessons,
    visibleDays,
    visibleHours,
    WEEKDAYS,
    type ClassOption,
    type ColourMode,
    type GridLesson,
  } from "#lib/timetable/week.js";
  import type {
    KeptTime,
    TimetableDetailedResponse,
    WeekDay,
  } from "#lib/types/db_raw_types.js";
  import type { Module } from "#lib/types/modules.js";
  import { loadModules } from "#lib/utils/fetch_from_cache.js";
  import ClassChooser from "./ClassChooser.svelte";
  import LessonBlock from "./LessonBlock.svelte";
  import TimetableSkeleton from "./TimetableSkeleton.svelte";

  interface TimetableGridProps {
    timetables: TimetableDetailedResponse[];
    acadYear: string;
    semester: number;
    timetable_name: string;
    /** Set while trying out a suggestion: the classes it moves, by {@link movedKey}. */
    moved?: ReadonlySet<string>;
    /** Opens the list of kept times. */
    onkepttimes: () => void;
  }
  const {
    timetables,
    acadYear,
    semester,
    timetable_name,
    moved,
    onkepttimes,
  }: TimetableGridProps = $props();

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
  const kept = $derived(
    room.keptTimes
      .map((time) => ({ time, day: keptDay(time) }))
      .filter((k) => k.day !== -1),
  );
  const hours = $derived(
    visibleHours([
      ...lessons,
      // A day off spans midnight to midnight, which needn't stretch the grid
      ...kept.filter((k) => k.time.kind !== "dayOff").map((k) => k.time),
    ]),
  );
  const dayCount = $derived(visibleDays([...lessons, ...kept]));
  const canEdit = $derived(room.canEdit && !moved);
  const isMoved = (lesson: (typeof lessons)[number]) =>
    lesson.owners.some((o) =>
      moved?.has(
        movedKey(o.timetableId, lesson.moduleCode, lesson.lesson.lessonType),
      ),
    );

  /** Where a stretch of the day sits in its column, in percent. */
  function position(start: number, end: number) {
    const total = (hours.end - hours.start) * 60;
    const from = Math.max(0, start - hours.start * 60);
    const to = Math.min(total, end - hours.start * 60);
    return `top: ${(from / total) * 100}%; height: ${((to - from) / total) * 100}%`;
  }

  let keepingLunch = false;
  async function keepLunch(day: number, gap: { start: number; end: number }) {
    if (keepingLunch) return;
    keepingLunch = true;
    await keepFree([
      {
        kind: "lunch",
        label: KEPT_KINDS.lunch.label,
        day: WEEKDAYS[day].toLowerCase() as WeekDay,
        ...lunchHour(gap),
      },
    ]);
    keepingLunch = false;
  }
  const keptTitle = (time: KeptTime) =>
    `${time.label}, ${keptHours(time)}: kept free for everyone`;

  // Only claimed when it's certain: everyone has a timetable, every lesson loaded, nothing mid-change
  const lunches = $derived(
    sharedView &&
      !moved &&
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
  const movesOn = (day: number) =>
    lessons.some((l) => l.day === day && isMoved(l));

  // A suggestion may leave the day on screen untouched, which would look like nothing happened
  $effect(() => {
    if (!moved?.size || !phone.current) return;
    untrack(() => {
      if (movesOn(phoneDay)) return;
      const day = lessons.find(isMoved)?.day;
      if (day !== undefined) chosenDay = day;
    });
  });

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

  const teaching = $derived(
    isTaught(
      timetables.find((t) => t.id === $chooseModState.selectedTimetableId)
        ?.metaData ?? [],
      $chooseModState.moduleCode,
    ),
  );
  let chooser: { lesson: GridLesson; anchor: DOMRect } | null = $state(null);
  // Without a pointer to hover with, the chooser is what says where else a class meets
  const noHover = new MediaQuery("hover: none", false);

  // A class can meet several times a week, so pointing at one meeting lights up the rest. A block
  // standing for many classes would light up nearly everything, which says nothing
  const MAX_LINKED_CLASSES = 3;
  let pointed: { key: string; classes: string[] } | null = $state(null);
  function pointAt(lesson: GridLesson | null) {
    if (!lesson) {
      pointed = null;
      return;
    }
    const { moduleCode } = lesson;
    const classes = lesson.classNos.map((no) =>
      classId(moduleCode, lesson.lesson.lessonType, no),
    );
    pointed =
      classes.length <= MAX_LINKED_CLASSES
        ? { key: lesson.key, classes }
        : null;
  }
  // Classes being taught are picked meeting by meeting, so nothing follows from one of them
  const isLinked = (lesson: GridLesson) =>
    !!pointed &&
    pointed.key !== lesson.key &&
    !(teaching && lesson.isChoice) &&
    classIdsOf(lesson).some((c) => pointed!.classes.includes(c));

  function stopChoosing() {
    if (!$chooseModState.lessonType) return;
    $chooseModState = NO_CHOICE;
    pointed = null;
  }

  function press(lesson: GridLesson, block: HTMLElement) {
    if (!$chooseModState.lessonType) {
      const owner = lesson.owners.find(
        (o) => o.timetableId === lesson.timetableId,
      );
      $chooseModState = {
        lessonType: lesson.lesson.lessonType,
        moduleCode: lesson.moduleCode,
        classNo: owner?.classNo ?? lesson.lesson.classNo,
        colour: lesson.colour,
        selectedTimetableId: lesson.timetableId,
      };
      return;
    }

    const { options } = lesson;
    if (
      options.length > 1 ||
      (options.length === 1 &&
        options[0].alsoAt &&
        !teaching &&
        noHover.current)
    ) {
      chooser = { lesson, anchor: block.getBoundingClientRect() };
    } else if (options.length === 1) {
      void pick(lesson.moduleCode, options[0]);
    } else if (
      teaching &&
      lesson.moduleCode === $chooseModState.moduleCode &&
      lesson.owners.some(
        (o) => o.timetableId === $chooseModState.selectedTimetableId,
      )
    ) {
      void pick(lesson.moduleCode, {
        classNo: lesson.lesson.classNo,
        lessonType: lesson.lesson.lessonType,
        slot: slotOf(lesson.lesson),
        selected: true,
      });
    } else stopChoosing();
  }

  async function pick(
    moduleCode: string,
    option: Pick<ClassOption, "classNo" | "lessonType" | "slot" | "selected">,
  ) {
    const id = $chooseModState.selectedTimetableId;
    if (!teaching) {
      stopChoosing();
      if (option.selected) return;
      await saveModules(id, timetable_name, (metaData) =>
        withClass(metaData, moduleCode, option.lessonType, option.classNo),
      );
      return;
    }

    const taught = lessons.filter(
      (l) =>
        l.moduleCode === moduleCode &&
        l.owners.some((o) => o.timetableId === id),
    );
    if (option.selected && taught.length === 1) {
      notify.info(
        `This is the last ${moduleCode} class. To drop it, remove the module.`,
      );
      return;
    }
    // Stays in this mode, as a TA usually has more than one class to pick
    await saveModules(id, timetable_name, (metaData) =>
      withTaughtMeeting(
        metaData,
        moduleCode,
        semesterLessons(modules.get(moduleCode), semester),
        option,
      ),
    );
  }
</script>

<!-- With the chooser open, Esc only closes that -->
<svelte:window
  onkeydown={(e) => e.key === "Escape" && !chooser && stopChoosing()}
/>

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
        {#if teaching}
          Pick the {$chooseModState.moduleCode} classes to teach from the faded ones.
          Click one again to drop it.
        {:else}
          Choose a new {$chooseModState.moduleCode}
          {$chooseModState.lessonType.toLowerCase()} from the faded classes{phone.current
            ? ""
            : ", or press Esc"}.
        {/if}
      </span>
      <button type="button" class="btn btn-sm" onclick={stopChoosing}
        >{teaching ? "Done" : "Cancel"}</button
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
      marked: moved ? movesOn(day) : lessonsOn(day),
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
        {@const gap = lunches.get(day)}
        {@const lunch =
          gap && overlapping({ day, ...gap }, room.keptTimes).length === 0
            ? gap
            : undefined}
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
          {#each kept.filter((k) => k.day === day) as { time } (time.id)}
            {@const Icon = KEPT_KINDS[time.kind].icon}
            <button
              type="button"
              class="kept absolute inset-x-0 flex cursor-pointer flex-col items-center justify-center gap-0.5 overflow-hidden px-1 text-center font-display text-base-content focus-visible:z-10 focus-visible:outline-2 focus-visible:-outline-offset-2"
              style={position(time.start, time.end)}
              title={keptTitle(time)}
              aria-label={keptTitle(time)}
              onclick={onkepttimes}
            >
              {#if people.length > 1}
                <BlobHuddle
                  profiles={timetables.map((t) => t.profile)}
                  size={1.5}
                  asleep={time.kind === "dayOff"}
                />
              {/if}
              <span
                class="flex max-w-full items-center gap-1 rounded-full bg-base-100 px-1.5"
              >
                <Icon size={12} class="shrink-0" aria-hidden="true" />
                <span class="truncate">{time.label}</span>
              </span>
            </button>
          {/each}
          {#if lunch}
            {@const hour = lunchHour(lunch)}
            <svelte:element
              this={canEdit ? "button" : "div"}
              type={canEdit ? "button" : undefined}
              role={canEdit ? "button" : undefined}
              class="group/lunch absolute inset-x-0 flex flex-col items-center justify-center gap-0.5 px-1 text-center font-display text-base-content focus-visible:outline-2 focus-visible:-outline-offset-2 {canEdit
                ? 'cursor-pointer hover:bg-base-200'
                : 'pointer-events-none'}"
              style={position(lunch.start, lunch.end)}
              title={canEdit
                ? `Keep ${clock(hour.start)}–${clock(hour.end)} free for everyone`
                : undefined}
              onclick={canEdit ? () => keepLunch(day, lunch) : undefined}
            >
              <BlobHuddle
                profiles={visibleTimetables.map((t) => t.profile)}
                size={1.5}
              />
              Lunch together?
            </svelte:element>
          {/if}
          {#each placements as placement (placement.item.key)}
            <LessonBlock
              {placement}
              {hours}
              {canEdit}
              runsInto={overlapping(placement.item, room.keptTimes).map(
                (k) => k.label,
              )}
              moved={isMoved(placement.item)}
              showOwner={sharedView}
              linked={isLinked(placement.item)}
              onpress={press}
              onpoint={pointAt}
            />
          {/each}
        </div>
      {/each}
    </div>
  </div>
{/if}

{#if chooser}
  {@const { lesson, anchor } = chooser}
  <ClassChooser
    {lesson}
    {anchor}
    {teaching}
    onpick={(option) => pick(lesson.moduleCode, option)}
    onpoint={(option) =>
      (pointed =
        option && !teaching
          ? {
              key: lesson.key,
              classes: [
                classId(lesson.moduleCode, option.lessonType, option.classNo),
              ],
            }
          : null)}
    onclose={() => {
      chooser = null;
      pointed = null;
    }}
  />
{/if}

<style>
  .kept {
    background: repeating-linear-gradient(
      -45deg,
      var(--color-base-200) 0 6px,
      var(--color-base-300) 6px 8px
    );
  }
</style>
