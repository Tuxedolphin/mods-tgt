<script lang="ts">
  import { tick, untrack } from "svelte";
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
  import {
    type Crowd,
    gatherCrowds,
    type GridItem,
    isCrowd,
    lessonsOf,
  } from "#lib/timetable/focus.js";
  import { layoutDay } from "#lib/timetable/layout.js";
  import { hasClass, slotOf } from "#lib/timetable/slots.js";
  import { applyChanges } from "#lib/timetable/better_fit.js";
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
    withTaughtMeeting,
  } from "#lib/timetable/modules.js";
  import { getRoomView } from "#lib/timetable/room_context.js";
  import {
    buildLessons,
    classId,
    classIdsOf,
    lessonId,
    clock,
    HOUR_HEIGHT_REM,
    lunchesTogether,
    MIN_LESSON_REM,
    semesterLessons,
    unlistedClasses,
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
  import CrowdBlock from "./CrowdBlock.svelte";
  import CrowdList from "./CrowdList.svelte";
  import LessonBlock from "./LessonBlock.svelte";
  import TimetableSkeleton from "./TimetableSkeleton.svelte";

  interface TimetableGridProps {
    timetables: TimetableDetailedResponse[];
    acadYear: string;
    semester: number;
    timetable_name: string;
    /** Set while trying out a suggestion: the classes it moves, by {@link lessonId}. */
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

  const FOCUSES = [
    { value: "me", label: "Me" },
    { value: "everyone", label: "Everyone" },
  ] as const;
  type Focus = (typeof FOCUSES)[number]["value"];
  const FOCUS_KEY = "planner-focus";
  let focus: Focus = $state(
    localStorage.getItem(FOCUS_KEY) === "everyone" ? "everyone" : "me",
  );
  function focusOn(value: Focus) {
    focus = value;
    localStorage.setItem(FOCUS_KEY, value);
  }
  const isMine = (lesson: GridLesson) =>
    lesson.owners.some(
      (o) => o.profile.userId === $currentUserInformation.userId,
    );
  // Someone only looking, or who hasn't added a class yet, has nothing to focus on
  const canFocus = $derived(
    sharedView &&
      visibleTimetables.some(
        (t) =>
          t.profile.userId === $currentUserInformation.userId &&
          t.metaData.some(hasClass),
      ),
  );
  /** Whether a class steps back for the viewer's own. Those being changed or moved are what to look at. */
  const isQuiet = (lesson: GridLesson) =>
    canFocus &&
    focus === "me" &&
    !isMine(lesson) &&
    !lesson.isChoice &&
    !isMoved(lesson) &&
    !(
      lesson.moduleCode === $chooseModState.moduleCode &&
      lesson.owners.some(
        (o) => o.timetableId === $chooseModState.selectedTimetableId,
      )
    );

  const unlisted = $derived(
    visibleTimetables
      .filter((t) => t.profile.userId === $currentUserInformation.userId)
      .flatMap((t) => unlistedClasses(t, modules)),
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
        lessonId(o.timetableId, lesson.moduleCode, lesson.lesson.lessonType),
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
      visibleTimetables.every((t) => t.metaData.some(hasClass))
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
  // The viewer's classes get the widest column, and a list needs more than a single class
  const OWN_WEIGHT = 2;
  const CROWD_WEIGHT = 1.5;
  const weightOf = (item: GridItem) => {
    if (isCrowd(item)) return CROWD_WEIGHT;
    return canFocus && focus === "me" && isMine(item) ? OWN_WEIGHT : 1;
  };
  const days = $derived(
    shownDays.map((day) => {
      const { quiet = [], loud = [] } = Object.groupBy(
        lessons.filter((l) => l.day === day),
        (l) => (isQuiet(l) ? "quiet" : "loud"),
      );
      return {
        day,
        placements: layoutDay<GridItem>(
          [...loud, ...gatherCrowds(quiet)],
          (item) => item,
          weightOf,
        ),
      };
    }),
  );
  const lessonsOn = (day: number) => lessons.some((l) => l.day === day);
  const choicesOn = (day: number) =>
    lessons.some((l) => l.day === day && l.isChoice);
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

  const changing = $derived(
    timetables.find((t) => t.id === $chooseModState.selectedTimetableId),
  );
  const teaching = $derived(
    isTaught(changing?.metaData ?? [], $chooseModState.moduleCode),
  );
  /** "Alex's " when it isn't the viewer's own timetable being changed. */
  const whose = $derived(
    changing && changing.profile.userId !== $currentUserInformation.userId
      ? `${displayName(changing.profile)}'s `
      : "",
  );
  let chooser: { lesson: GridLesson; anchor: DOMRect } | null = $state(null);
  let openCrowd: { key: string; anchor: DOMRect } | null = $state(null);
  // Looked up afresh, as someone else's edit can change or break up the crowd while its list is open
  const listedCrowd = $derived(
    days
      .flatMap((d) => d.placements.map((p) => p.item))
      .filter(isCrowd)
      .find((c) => c.key === openCrowd?.key),
  );
  $effect(() => {
    if (openCrowd && !listedCrowd) openCrowd = null;
  });
  // Without a pointer to hover with, the chooser is what says where else a class meets
  const noHover = new MediaQuery("hover: none", false);

  // A class can meet several times a week, so pointing at one meeting fades all but the rest of them.
  // A block standing for many classes would leave nearly everything lit, which says nothing
  const MAX_LINKED_CLASSES = 3;
  let pointed = $state<{
    key: string;
    classes: string[];
    /** One to pick from, rather than one already drawn. */
    option: boolean;
  } | null>(null);
  function pointAt(lesson: GridLesson | null, option?: ClassOption) {
    const classNos = option ? [option.classNo] : (lesson?.classNos ?? []);
    pointed =
      lesson && classNos.length <= MAX_LINKED_CLASSES
        ? {
            key: lesson.key,
            classes: classNos.map((no) =>
              classId(lesson.moduleCode, lesson.lesson.lessonType, no),
            ),
            option: !!option || lesson.isChoice,
          }
        : null;
  }
  // Classes being taught are picked meeting by meeting, so nothing follows from one of them
  const isLinked = (lesson: GridLesson) =>
    !!pointed &&
    pointed.key !== lesson.key &&
    !(teaching && lesson.isChoice) &&
    classIdsOf(lesson).some((c) => pointed!.classes.includes(c));
  // While choosing, the pointer rests on the class just clicked; fading for that one would hide the
  // classes there are to choose from
  const showingLinked = $derived(
    (!$chooseModState.lessonType || !!pointed?.option) &&
      days.some((d) =>
        d.placements.some((p) => lessonsOf(p.item).some(isLinked)),
      ),
  );
  const isFaded = (lesson: GridLesson) =>
    showingLinked && pointed?.key !== lesson.key && !isLinked(lesson);

  let grid: HTMLElement | undefined = $state();
  function stopChoosing() {
    if (!$chooseModState.lessonType) return;
    const { selectedTimetableId, moduleCode, lessonType } = $chooseModState;
    $chooseModState = NO_CHOICE;
    pointed = null;
    void returnFocus(lessonId(selectedTimetableId, moduleCode, lessonType));
  }

  // The button just pressed is often gone, which would send the next Tab back to the top of the page
  async function returnFocus(id: string) {
    await tick();
    if (document.activeElement && document.activeElement !== document.body)
      return;
    const block = [
      ...(grid?.querySelectorAll<HTMLElement>("[data-lesson]") ?? []),
    ].find((b) => b.dataset.lesson!.split("\n").includes(id));
    block?.focus({ preventScroll: true });
    if (block?.matches(":focus-visible"))
      block.scrollIntoView({ block: "nearest" });
  }

  function startChoosing({ lesson, moduleCode, timetableId }: GridLesson) {
    $chooseModState = {
      lessonType: lesson.lessonType,
      moduleCode,
      selectedTimetableId: timetableId,
    };
  }

  function press(lesson: GridLesson, block: HTMLElement) {
    if (!$chooseModState.lessonType) {
      startChoosing(lesson);
      return;
    }

    const [first, ...more] = lesson.options;
    if (!first) stopChoosing();
    else if (more.length > 0 || (first.alsoAt && noHover.current)) {
      chooser = { lesson, anchor: block.getBoundingClientRect() };
    } else void pick(lesson, first);
  }

  function pressCrowd(crowd: Crowd, block: HTMLElement) {
    if ($chooseModState.lessonType) stopChoosing();
    else openCrowd = { key: crowd.key, anchor: block.getBoundingClientRect() };
  }

  function pickFromCrowd(lesson: GridLesson) {
    startChoosing(lesson);
    // The class comes out of the list while it is being changed, which removes the block pressed
    void returnFocus(
      lessonId(lesson.timetableId, lesson.moduleCode, lesson.lesson.lessonType),
    );
  }

  const runsInto = (lesson: GridLesson) =>
    overlapping(lesson, room.keptTimes).map((k) => k.label);

  async function pick(
    { moduleCode, lesson }: GridLesson,
    { classNo, selected }: ClassOption,
  ) {
    const id = $chooseModState.selectedTimetableId;
    const { lessonType } = lesson;
    if (!teaching) {
      const userId = changing?.profile.userId;
      const from = changing?.metaData.find(
        (m) => m.moduleCode === moduleCode && m.lessonType === lessonType,
      )?.lessonNo;
      const message = `Moved ${whose || "your "}${moduleCode} ${lessonType.toLowerCase()} to ${classNo}.`;
      stopChoosing();
      if (selected || userId === undefined || from === undefined) return;
      await applyChanges(
        [
          {
            userId,
            timetableId: id,
            moduleCode,
            lessonType,
            from,
            to: classNo,
          },
        ],
        message,
      );
      return;
    }

    // Stays in this mode, as a TA usually has more than one class to pick
    const changed = withTaughtMeeting(
      changing?.metaData ?? [],
      moduleCode,
      semesterLessons(modules.get(moduleCode), semester),
      { lessonType, lessonNo: classNo, slot: slotOf(lesson) },
    );
    if (changed) await saveModules(id, timetable_name, () => changed);
    else {
      notify.info(
        `This is the last ${moduleCode} class. To drop it, remove the module.`,
      );
    }
  }
</script>

<!-- With a list open, Esc only closes that -->
<svelte:window
  onkeydown={(e) =>
    e.key === "Escape" && !chooser && !openCrowd && stopChoosing()}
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

{#if unlisted.length > 0}
  <div role="status" class="mb-2 alert alert-soft text-sm alert-warning">
    <span>
      NUSMods no longer lists your {unlisted.join(", ")}
      {unlisted.length === 1 ? "class" : "classes"}. To pick again, remove the
      module and add it back.
    </span>
  </div>
{/if}

<!-- One row whose height doesn't change, so choosing a class doesn't push the grid down -->
<div
  class="mb-2 flex min-h-9 items-center gap-2 text-xs max-md:flex-col max-md:items-stretch"
>
  {#if $chooseModState.lessonType}
    <div role="status" class="flex flex-1 items-center gap-2">
      <span>
        {#if teaching}
          Pick {whose || "the "}{$chooseModState.moduleCode} classes to teach from
          the dashed ones. Click one again to drop it.
        {:else}
          Choose {whose ? `${whose}new` : "a new"}
          {$chooseModState.moduleCode}
          {$chooseModState.lessonType.toLowerCase()} from the dashed classes{phone.current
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
      class="flex min-w-0 flex-1 [scrollbar-width:thin] items-center gap-1.5 overflow-x-auto py-0.5 *:shrink-0"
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
      <div
        class="ml-auto flex shrink-0 flex-wrap items-center gap-2 max-md:ml-0"
      >
        {#if canFocus}
          <!-- Speaks for itself beside the names, where space is short -->
          <span class="text-base-content/80 max-xl:hidden">Focus on</span>
          <SegmentedControl
            label="Focus on"
            options={FOCUSES}
            value={focus}
            onchange={focusOn}
          />
        {/if}
        <div class="flex items-center gap-2 md:ml-2">
          <span class="text-base-content/80">Colour by</span>
          <SegmentedControl
            label="Colour lessons by"
            options={COLOUR_MODES}
            value={colourMode}
            onchange={(mode) => (colourChoice = mode)}
          />
        </div>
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
      marked: moved
        ? movesOn(day)
        : $chooseModState.lessonType
          ? choicesOn(day)
          : lessonsOn(day),
    }))}
    markedMeans={moved
      ? "classes move"
      : $chooseModState.lessonType
        ? "has classes to pick"
        : "has classes"}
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
      bind:this={grid}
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
        <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
        <div
          role="group"
          aria-label={WEEKDAYS[day]}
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
                size={2}
              />
              <span
                class="rounded-box bg-base-100 px-2 leading-tight group-hover/lunch:bg-base-200 lg:text-sm"
                >Lunch together<span class="sr-only">
                  on {WEEKDAYS[day]}</span
                >?</span
              >
            </svelte:element>
          {/if}
          {#each placements as placement (placement.item.key)}
            {@const { item } = placement}
            {#if isCrowd(item)}
              <CrowdBlock
                placement={{ ...placement, item }}
                position={position(item.start, item.end)}
                {isFaded}
                runsInto={item.lessons.some((l) => runsInto(l).length > 0)}
                onpress={pressCrowd}
              />
            {:else}
              <LessonBlock
                placement={{ ...placement, item }}
                {hours}
                {canEdit}
                runsInto={runsInto(item)}
                moved={isMoved(item)}
                showOwner={sharedView}
                linked={isLinked(item)}
                faded={isFaded(item)}
                quiet={isQuiet(item)}
                onpress={press}
                onpoint={(lesson) => pointAt(lesson)}
              />
            {/if}
          {/each}
        </div>
      {/each}
    </div>
  </div>
{/if}

{#if chooser}
  <!-- Clicking another block while it is open starts it afresh there -->
  {#key chooser}
    {@const { lesson, anchor } = chooser}
    <ClassChooser
      {lesson}
      {anchor}
      onpick={(option) => pick(lesson, option)}
      onpoint={(option) =>
        option && !teaching ? pointAt(lesson, option) : pointAt(null)}
      onclose={() => {
        chooser = null;
        pointed = null;
      }}
    />
  {/key}
{/if}

{#if openCrowd && listedCrowd}
  {#key openCrowd}
    <CrowdList
      crowd={listedCrowd}
      anchor={openCrowd.anchor}
      onpick={canEdit ? pickFromCrowd : undefined}
      {runsInto}
      onclose={() => (openCrowd = null)}
    />
  {/key}
{/if}
