<script lang="ts">
  import { hasClass } from "#lib/timetable/slots.js";
  import { ArrowRight, Check, TriangleAlert, X } from "@lucide/svelte";
  import { onMount } from "svelte";
  import DayPicker from "#lib/components/DayPicker.svelte";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import PersonBlob from "#lib/components/Profile/PersonBlob.svelte";
  import SegmentedControl from "#lib/components/SegmentedControl.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import { notify } from "#lib/stores/toasts.js";
  import {
    applyChanges,
    describeIssue,
    isOutdated,
  } from "#lib/timetable/better_fit.js";
  import { getRoomView } from "#lib/timetable/room_context.js";
  import { clock } from "#lib/timetable/week.js";
  import type {
    FitPreferences,
    LessonChange,
    LessonKey,
    SolveFocus,
    SolveResponse,
    SolveScope,
    TimetableDetailedResponse,
  } from "#lib/types/db_raw_types.js";
  import {
    get_better_fit,
    get_fit_preferences,
    save_fit_preferences,
    solve_better_fit,
  } from "#lib/utils/db_operations.js";
  import { displayName } from "#lib/utils/formatting_utils.js";
  import { LESSON_TYPE_ABBREV } from "#lib/utils/nusmods_parser.js";

  interface BetterFitPanelProps {
    roomId: string;
    timetables: TimetableDetailedResponse[];
    /** Open on the suggestion someone made for everyone. */
    showLatest: boolean;
    /** The changes to try out on the grid, or none. */
    onpreview: (changes: LessonChange[] | null) => void;
    /** The viewer changed which of their classes they skip. */
    onskip: (skipped: LessonKey[]) => void;
    onclose: () => void;
  }
  const {
    roomId,
    timetables,
    showLatest,
    onpreview,
    onskip,
    onclose,
  }: BetterFitPanelProps = $props();

  const room = getRoomView();
  const id = $props.id();
  const me = $derived($currentUserInformation.userId);
  const mine = $derived(timetables.find((t) => t.profile.userId === me));
  // Classes someone teaches are fixed, so there is nothing to decide about them
  const movable = $derived(
    mine?.metaData.filter((m) => !m.isTa && hasClass(m)) ?? [],
  );
  const isGroup = $derived(timetables.length > 1);
  const profileOf = (userId: string) =>
    timetables.find((t) => t.profile.userId === userId)?.profile;
  const nameOf = (userId: string) => {
    const profile = profileOf(userId);
    return profile ? displayName(profile, me) : "Someone";
  };

  let preferences: FitPreferences = $state({
    earliestStart: 540,
    latestEnd: null,
    daysOff: [],
    lunchBreak: true,
    compactDays: false,
    fewerCampusDays: false,
    maxConsecutiveHours: null,
    pinned: [],
    recorded: [],
  });
  let scope: SolveScope = $state("me");
  let focus: SolveFocus = $state("balanced");
  let step: "loading" | "failed" | "setup" | "solving" | "result" =
    $state("loading");
  let problem = $state("");
  let result = $state<SolveResponse | null>(null);
  /** Someone's earlier suggestion for everyone that still fits the timetables. */
  let latest = $state<SolveResponse | null>(null);
  let option = $state(0);
  let applying = $state(false);
  let heading: HTMLHeadingElement | undefined = $state();
  let search: AbortController | undefined;
  let closed = false;

  const solution = $derived(result?.solutions[option]);
  const outdated = $derived(
    !applying && !!result && isOutdated(result, timetables, room.keptTimes),
  );
  const undecided = $derived(
    result?.withoutPreferences.filter((u) => u !== me) ?? [],
  );
  const changesByPerson = $derived(
    Map.groupBy(solution?.changes ?? [], (c) => c.userId),
  );

  onMount(() => {
    heading?.scrollIntoView({ block: "nearest" });
    void load();
    return () => {
      closed = true;
      search?.abort();
      onpreview(null);
    };
  });

  async function load() {
    step = "loading";
    problem = "";
    if (!mine) scope = "everyone";
    const [saved, found] = await Promise.all([
      get_fit_preferences(roomId),
      isGroup ? get_better_fit(roomId) : null,
    ]);
    if (closed) return;
    // Searching saves the form, so it mustn't open on defaults in place of someone's own answers
    if (saved.isErr()) {
      problem = saved.error;
      step = "failed";
      return;
    }
    if (saved.value) preferences = saved.value;
    if (
      found?.isOk() &&
      found.value.solutions[0].changes.length > 0 &&
      !isOutdated(found.value, timetables, room.keptTimes)
    ) {
      latest = found.value;
    }
    if (showLatest && latest) {
      show(latest);
      return;
    }
    if (showLatest) {
      problem = found?.isErr()
        ? found.error
        : "That suggestion no longer fits, as the timetables have changed.";
    }
    step = "setup";
  }

  function show(response: SolveResponse) {
    result = response;
    step = "result";
    tryOut(0);
    heading?.focus();
  }

  function tryOut(index: number) {
    option = index;
    onpreview(result!.solutions[index].changes);
  }

  function back() {
    step = "setup";
    result = null;
    onpreview(null);
    heading?.focus();
  }

  async function find(event: SubmitEvent) {
    event.preventDefault();
    const { earliestStart, latestEnd } = preferences;
    if (earliestStart && latestEnd && earliestStart >= latestEnd) {
      problem = "Your day has to end after it starts.";
      return;
    }
    problem = "";
    step = "solving";
    const mySearch = (search = new AbortController());
    const saved = await save_fit_preferences(roomId, preferences);
    const found = saved.isErr()
      ? saved
      : await solve_better_fit(roomId, { scope, focus }, mySearch.signal);
    if (saved.isOk()) onskip($state.snapshot(preferences.recorded));
    if (mySearch.signal.aborted) return;
    if (found.isErr()) {
      problem = found.error;
      step = "setup";
    } else show(found.value);
  }

  function cancel() {
    search?.abort();
    step = "setup";
  }

  async function apply() {
    if (!solution || applying) return;
    applying = true;
    const changes = solution.changes;
    onpreview(null);
    const applied = await applyChanges(changes);
    applying = false;
    if (applied) onclose();
    else notify.error("Not every class was moved. Check the timetable.");
  }

  const FOCUSES = [
    { value: "balanced", label: "Balance" },
    { value: "together", label: "Together" },
  ] as const;
  const SCOPES = [
    { value: "me", label: "Just mine" },
    { value: "everyone", label: "Everyone's" },
  ] as const;
  const STARTS = [540, 600, 660, 720];
  const ENDS = [960, 1020, 1080, 1140, 1200];

  type Treatment = "move" | "keep" | "skip";
  const same = (a: LessonKey, b: LessonKey) =>
    a.moduleCode === b.moduleCode && a.lessonType === b.lessonType;
  const treatmentOf = (lesson: LessonKey): Treatment =>
    preferences.pinned.some((l) => same(l, lesson))
      ? "keep"
      : preferences.recorded.some((l) => same(l, lesson))
        ? "skip"
        : "move";
  function treat({ moduleCode, lessonType }: LessonKey, treatment: Treatment) {
    const key = { moduleCode, lessonType };
    const others = (list: LessonKey[]) => list.filter((l) => !same(l, key));
    preferences.pinned = others(preferences.pinned);
    preferences.recorded = others(preferences.recorded);
    if (treatment === "keep") preferences.pinned.push(key);
    if (treatment === "skip") preferences.recorded.push(key);
  }
  // Lectures are what people skip, so those are asked about up front; the full list has the rest
  const skippable = $derived(
    movable.filter(
      (l) => l.lessonType.includes("Lecture") || treatmentOf(l) === "skip",
    ),
  );
  const skipped = $derived(movable.filter((l) => treatmentOf(l) === "skip"));
  const kept = $derived(movable.filter((l) => treatmentOf(l) === "keep"));
  const abbreviate = (lessonType: string) =>
    LESSON_TYPE_ABBREV[lessonType] ?? lessonType;
  const classes = (n: number) => `${n} ${n === 1 ? "class" : "classes"}`;
  const listed = (names: string[]) =>
    new Intl.ListFormat("en", { type: "conjunction" }).format(names);
</script>

<section
  aria-labelledby="{id}-heading"
  class="rounded-box border-[1.5px] border-base-content/80 p-4"
>
  <div class="mb-3 flex items-center justify-between gap-2">
    <h2
      id="{id}-heading"
      class="text-lg font-semibold outline-none"
      tabindex="-1"
      bind:this={heading}
    >
      {step === "result" ? "Try it on" : "Find a better fit"}
    </h2>
    <button
      type="button"
      class="btn btn-circle btn-ghost btn-sm"
      aria-label="Close better fit"
      title="Close"
      onclick={onclose}><X size={18} /></button
    >
  </div>

  {#if step === "loading"}
    <div role="status" aria-label="Loading your preferences" class="grid gap-3">
      <div class="h-8 skeleton"></div>
      <div class="h-8 skeleton"></div>
      <div class="h-24 skeleton"></div>
    </div>
  {:else if step === "failed"}
    <div role="alert" class="flex flex-col items-start gap-3 text-sm">
      <p>{problem}</p>
      <button type="button" class="btn btn-sm" onclick={load}>Try again</button>
    </div>
  {:else if step === "solving"}
    <div
      role="status"
      class="flex flex-col items-center gap-3 py-8 text-center"
    >
      <div class="motion-safe:animate-bounce">
        <BlobHuddle
          profiles={(scope === "me" && mine ? [mine] : timetables)
            .slice(0, 6)
            .map((t) => t.profile)}
          size={2.5}
        />
      </div>
      <p class="font-display font-medium">Shuffling classes around…</p>
      <p class="text-sm text-base-content/80">This can take several seconds.</p>
      <button type="button" class="btn btn-sm" onclick={cancel}>Cancel</button>
    </div>
  {:else if step === "result" && result && solution}
    <div class="flex flex-col gap-4 text-sm">
      {#if result.requestedBy !== me}
        <p>{nameOf(result.requestedBy)} found this for everyone.</p>
      {/if}
      {#if result.solutions.length > 1}
        <div class="flex items-center gap-3">
          <span class="font-medium">Option</span>
          <SegmentedControl
            class="flex-1"
            label="Option"
            options={result.solutions.map((_, i) => ({
              value: i,
              label: `${i + 1}`,
            }))}
            value={option}
            onchange={tryOut}
          />
        </div>
      {/if}

      <div role="status" class="flex flex-col gap-1">
        {#if solution.changes.length === 0}
          <p class="font-display text-base font-medium">
            This is already the best fit.
          </p>
        {:else}
          {#if isGroup}
            <p class="font-display text-base font-medium">
              {classes(solution.sharedClasses.length)} together{result.sharedBefore ===
              solution.sharedClasses.length
                ? ", same as now"
                : `, ${solution.sharedClasses.length > result.sharedBefore ? "up" : "down"} from ${result.sharedBefore}`}
            </p>
          {/if}
          <p class="text-base-content/80">
            {classes(solution.changes.length)} would move, marked on the timetable.
            Nothing changes until you apply it.
          </p>
        {/if}
      </div>

      {#if changesByPerson.size > 0}
        <ul class="flex flex-col gap-3">
          {#each changesByPerson as [userId, changes] (userId)}
            {@const profile = profileOf(userId)}
            <li>
              {#if isGroup}
                <div class="mb-1 flex items-center gap-1.5 font-medium">
                  {#if profile}<PersonBlob {profile} class="size-6" />{/if}
                  {nameOf(userId)}
                </div>
              {/if}
              <ul class="flex flex-col gap-0.5">
                {#each changes as change (change.moduleCode + change.lessonType)}
                  <li class="flex items-center gap-1.5">
                    <span class="font-display font-medium"
                      >{change.moduleCode}</span
                    >
                    {abbreviate(change.lessonType)}
                    {change.from}
                    <ArrowRight size={14} aria-label="to" />
                    <span class="font-medium">{change.to}</span>
                  </li>
                {/each}
              </ul>
            </li>
          {/each}
        </ul>
      {/if}

      {#if solution.issues.length > 0}
        <div class="rounded-box bg-base-200 p-3">
          <p class="flex items-center gap-1.5 font-medium">
            <TriangleAlert size={16} aria-hidden="true" /> Couldn't be avoided
          </p>
          <ul class="mt-1 list-disc pl-5">
            {#each solution.issues as issue, i (i)}
              <li>
                {issue.userId === me ? "Your" : `${nameOf(issue.userId)}'s`}
                {describeIssue(issue)}
              </li>
            {/each}
          </ul>
        </div>
      {/if}

      {#if result.requestedBy === me && skipped.length > 0}
        <p class="text-base-content/80">
          Ignored, as you skip {skipped.length === 1 ? "it" : "them"}: {listed(
            skipped.map((s) => `${s.moduleCode} ${s.lessonType.toLowerCase()}`),
          )}.
        </p>
      {/if}
      {#if result.skipped.length > 0}
        <p class="text-base-content/80">
          Left alone, as NUSMods doesn't list them any more: {listed([
            ...new Set(
              result.skipped.map(
                (s) => `${s.moduleCode} ${s.lessonType.toLowerCase()}`,
              ),
            ),
          ])}.
        </p>
      {/if}
      {#if undecided.length > 0}
        <p class="text-base-content/80">
          {listed(undecided.map(nameOf))}
          {undecided.length === 1 ? "hasn't" : "haven't"} said what they prefer, so
          this assumes a lunch break and nothing before 09:00.
        </p>
      {/if}

      {#if outdated}
        <p role="alert" class="font-medium">
          Someone has changed these classes since. Look again for a fresh fit.
        </p>
      {/if}
      <div class="flex gap-2 *:flex-1">
        <button type="button" class="btn" onclick={back}>
          {outdated ? "Look again" : "Back"}
        </button>
        {#if room.canEdit && solution.changes.length > 0 && !outdated}
          <button
            type="button"
            class="btn btn-primary"
            disabled={applying}
            onclick={apply}
          >
            {#if applying}<span class="loading loading-sm loading-spinner"
              ></span>{/if}
            Apply
          </button>
        {/if}
      </div>
    </div>
  {:else if step === "setup"}
    <form class="flex flex-col gap-4 text-sm" onsubmit={find}>
      {#if latest}
        <div
          class="flex items-center justify-between gap-2 rounded-box bg-base-200 p-3"
        >
          <span>
            {latest.requestedBy === me
              ? "You have a suggestion for everyone."
              : `${nameOf(latest.requestedBy)} has a suggestion for everyone.`}
          </span>
          <button
            type="button"
            class="btn btn-sm"
            onclick={() => latest && show(latest)}>See it</button
          >
        </div>
      {/if}

      {#if isGroup}
        {#if mine}
          <div>
            <p class="mb-1 font-medium">Whose classes can move?</p>
            <SegmentedControl
              label="Whose classes can move?"
              options={SCOPES}
              value={scope}
              onchange={(v) => (scope = v)}
            />
          </div>
        {/if}
        <div>
          <p class="mb-1 font-medium">What matters more?</p>
          <SegmentedControl
            label="What matters more?"
            options={FOCUSES}
            value={focus}
            onchange={(v) => (focus = v)}
          />
          <p class="mt-1 text-xs text-base-content/80">
            {focus === "balanced"
              ? "Share classes, without giving up everyone's preferences."
              : "Share as many classes as possible, even at awkward hours."}
          </p>
        </div>
      {/if}

      {#if mine}
        <div class="grid grid-cols-2 gap-3">
          <div>
            <label class="mb-1 block font-medium" for="{id}-earliest"
              >Start after</label
            >
            <select
              id="{id}-earliest"
              class="select w-full select-sm"
              bind:value={preferences.earliestStart}
            >
              <option value={null}>Any time</option>
              {#each STARTS as time (time)}
                <option value={time}>{clock(time)}</option>
              {/each}
            </select>
          </div>
          <div>
            <label class="mb-1 block font-medium" for="{id}-latest"
              >Finish by</label
            >
            <select
              id="{id}-latest"
              class="select w-full select-sm"
              bind:value={preferences.latestEnd}
            >
              <option value={null}>Any time</option>
              {#each ENDS as time (time)}
                <option value={time}>{clock(time)}</option>
              {/each}
            </select>
          </div>
        </div>

        <div>
          <p class="mb-1 font-medium">Days you want off</p>
          <DayPicker
            label="Days you want off"
            bind:value={preferences.daysOff}
          />
        </div>

        <div class="flex flex-col gap-2">
          {#each [["lunchBreak", "An hour for lunch"], ["compactDays", "Fewer gaps between classes"], ["fewerCampusDays", "Fewer days on campus"]] as const as [key, text] (key)}
            <label class="flex min-h-6 cursor-pointer items-center gap-2">
              <input
                type="checkbox"
                class="checkbox rounded-md checkbox-sm"
                bind:checked={preferences[key]}
              />
              {text}
            </label>
          {/each}
          <div class="flex items-center justify-between gap-2">
            <label for="{id}-row">Hours in a row</label>
            <select
              id="{id}-row"
              class="select w-28 select-sm"
              bind:value={preferences.maxConsecutiveHours}
            >
              <option value={null}>No limit</option>
              {#each [2, 3, 4] as hours (hours)}
                <option value={hours}>Up to {hours}</option>
              {/each}
            </select>
          </div>
        </div>

        {#if skippable.length > 0}
          <fieldset>
            <legend class="mb-1 font-medium">Any lectures you skip?</legend>
            <div class="flex flex-wrap gap-1.5">
              {#each skippable as lesson (lesson.moduleCode + lesson.lessonType)}
                {@const skips = treatmentOf(lesson) === "skip"}
                <button
                  type="button"
                  class="btn btn-sm {skips ? 'btn-primary' : ''}"
                  aria-pressed={skips}
                  aria-label="Skip {lesson.moduleCode} {lesson.lessonType}"
                  onclick={() => treat(lesson, skips ? "move" : "skip")}
                >
                  {#if skips}<Check size={14} aria-hidden="true" />{/if}
                  {lesson.moduleCode}
                  {abbreviate(lesson.lessonType)}
                </button>
              {/each}
            </div>
            <p class="mt-1 text-xs text-base-content/80">
              These are ignored: other classes and lunch can go over them.
            </p>
          </fieldset>
        {/if}

        {#if movable.length > 0}
          <details class="group">
            <summary
              class="cursor-pointer rounded-field font-medium focus-visible:outline-2 focus-visible:outline-offset-2"
            >
              Keep or skip other classes{kept.length > 0
                ? ` (${kept.length} kept)`
                : ""}
            </summary>
            <ul class="mt-2 flex flex-col gap-1.5">
              {#each movable as lesson (lesson.moduleCode + lesson.lessonType)}
                <li class="flex items-center justify-between gap-2">
                  <span>
                    <span class="font-display font-medium"
                      >{lesson.moduleCode}</span
                    >
                    {abbreviate(lesson.lessonType)}
                  </span>
                  <select
                    class="select w-32 select-sm"
                    aria-label="{lesson.moduleCode} {lesson.lessonType}"
                    value={treatmentOf(lesson)}
                    onchange={(e) =>
                      treat(lesson, e.currentTarget.value as Treatment)}
                  >
                    <option value="move">Can move</option>
                    <option value="keep">Keep as is</option>
                    <option value="skip">Skip it</option>
                  </select>
                </li>
              {/each}
            </ul>
          </details>
        {/if}
      {/if}

      <div role="alert">
        {#if problem}<p class="text-error-text">{problem}</p>{/if}
      </div>
      <button class="btn btn-primary">Find a better fit</button>
    </form>
  {/if}
</section>
