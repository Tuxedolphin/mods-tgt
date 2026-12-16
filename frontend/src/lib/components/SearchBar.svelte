<script lang="ts">
  import { get } from "svelte/store";
  import { currentlySelectedMods } from "$lib/shared/shared.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import { notify } from "$lib/stores/toasts";
  import type { TimetablePostTemplate } from "$lib/types/db_raw_types";
  import type { ModSummary } from "$lib/types/mod_summaries";
  import {
    getFullModInfo,
    getListOfModsSummary,
  } from "$lib/utils/fetch_from_cache";
  import {
    checkModAlreadyAdded,
    createModEntry,
  } from "$lib/utils/format_db_information";
  import { searchModules } from "$lib/utils/module_search";

  interface SearchBarProps {
    acadYear: string;
    semester: number;
    timetable_id: string | undefined;
    timetable_name: string;
    user_favourite_color: string;
  }
  const {
    acadYear,
    semester,
    timetable_id,
    timetable_name,
    user_favourite_color,
  }: SearchBarProps = $props();

  const listId = $props.id();
  let allModules: ModSummary[] | undefined = $state();
  let loadFailed = $state(false);
  let query = $state("");
  let open = $state(false);
  let active = $state(0);
  let adding = $state(false);

  async function loadList() {
    loadFailed = false;
    try {
      allModules = await getListOfModsSummary(acadYear);
    } catch {
      loadFailed = true;
    }
  }

  $effect(() => {
    void acadYear;
    void loadList();
  });

  const results = $derived(
    allModules ? searchModules(allModules, query, semester) : [],
  );
  const showList = $derived(open && query.trim().length > 0);
  const offered = (mod: ModSummary) => mod.semesters.includes(semester);
  const addedCodes = $derived(
    new Set(
      $currentlySelectedMods
        .find((t) => t.id === timetable_id)
        ?.metaData.map((m) => m.moduleCode) ?? [],
    ),
  );
  const available = (mod: ModSummary) =>
    offered(mod) && !addedCodes.has(mod.moduleCode);
  const optionId = (i: number) => `${listId}-${i}`;

  function onInput() {
    open = true;
    active = 0;
  }

  function move(step: number) {
    if (results.length === 0) return;
    open = true;
    active = (active + step + results.length) % results.length;
    document
      .getElementById(optionId(active))
      ?.scrollIntoView({ block: "nearest" });
  }

  function onkeydown(e: KeyboardEvent) {
    if (e.key === "ArrowDown") move(1);
    else if (e.key === "ArrowUp") move(-1);
    else if (e.key === "Enter" && showList && results[active]) {
      void add(results[active]);
    } else if (e.key === "Escape") {
      if (showList) open = false;
      else query = "";
    } else return;
    e.preventDefault();
  }

  async function add(mod: ModSummary) {
    if (!available(mod) || adding) return;
    adding = true;
    try {
      await addModule(mod);
    } finally {
      adding = false;
    }
  }

  async function addModule(mod: ModSummary) {
    let timetableId = timetable_id;
    // Someone joining a room has no timetable in it until they add their first module
    if (!timetableId) {
      const info_to_post: TimetablePostTemplate = {
        academicYear: acadYear,
        metaData: [],
        name: timetable_name,
        semester,
      };
      if (!(await roomHub.edit("CreateTimetable", info_to_post))) return;
      timetableId = timetable_id;
      if (!timetableId) return;
    }

    if (
      checkModAlreadyAdded(
        $currentlySelectedMods,
        acadYear,
        semester,
        timetableId,
        mod.moduleCode,
      )
    ) {
      notify.info(`${mod.moduleCode} is already in your timetable.`);
      return;
    }

    let lessons;
    try {
      const full = await getFullModInfo(mod.moduleCode, acadYear);
      lessons = full.semesterData.find(
        (s) => s.semester === semester,
      )?.timetable;
    } catch {
      notify.error(
        `Couldn't load ${mod.moduleCode} from NUSMods. Please try again.`,
      );
      return;
    }
    if (!lessons) return;

    currentlySelectedMods.set(
      await createModEntry(
        $currentlySelectedMods,
        acadYear,
        semester,
        timetableId,
        mod.moduleCode,
        lessons,
        user_favourite_color,
      ),
    );
    const metaData = get(currentlySelectedMods).find(
      (t) => t.id === timetableId,
    )?.metaData;
    await roomHub.edit("UpdateTimetable", timetableId, {
      Name: timetable_name,
      MetaData: metaData,
    });

    query = "";
    open = false;
  }
</script>

<div class="relative">
  <label class="input w-full">
    <span class="sr-only">Add a module</span>
    <svg
      class="size-4 opacity-60"
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="2"
      aria-hidden="true"
      ><circle cx="11" cy="11" r="8" /><path d="m21 21-4.3-4.3" /></svg
    >
    <input
      type="text"
      role="combobox"
      autocomplete="off"
      spellcheck="false"
      placeholder="Add a module"
      aria-autocomplete="list"
      aria-expanded={showList}
      aria-controls={listId}
      aria-activedescendant={showList && results[active]
        ? optionId(active)
        : undefined}
      bind:value={query}
      oninput={onInput}
      onfocus={() => (open = true)}
      onblur={() => (open = false)}
      {onkeydown}
    />
    {#if adding}
      <span
        class="loading loading-xs loading-spinner"
        aria-label="Adding module"
      ></span>
    {/if}
  </label>

  {#if showList}
    <ul
      id={listId}
      role="listbox"
      aria-label="Modules"
      class="absolute top-full left-0 z-20 mt-1 max-h-72 w-max max-w-[min(32rem,calc(100vw-2rem))] min-w-full overflow-y-auto rounded-box border border-base-300 bg-base-100 p-1 shadow-lg"
    >
      {#if loadFailed}
        <li class="flex items-center justify-between gap-2 p-2 text-sm">
          Couldn't load the module list.
          <button
            class="btn btn-xs"
            onmousedown={(e) => e.preventDefault()}
            onclick={loadList}>Try again</button
          >
        </li>
      {:else if !allModules}
        <li class="flex items-center gap-2 p-2 text-sm text-base-content/80">
          <span class="loading loading-xs loading-spinner"></span>
          Loading modules…
        </li>
      {:else if results.length === 0}
        <li class="p-2 text-sm text-base-content/80">
          No modules match “{query.trim()}”.
        </li>
      {:else}
        {#each results as mod, i (mod.moduleCode)}
          <!-- Keyboard selection goes through the combobox input, per the ARIA combobox pattern -->
          <!-- svelte-ignore a11y_click_events_have_key_events -->
          <li
            id={optionId(i)}
            role="option"
            aria-selected={i === active}
            aria-disabled={!available(mod)}
            class="flex cursor-pointer items-baseline gap-2 rounded-field px-2 py-1.5 text-sm {i ===
            active
              ? 'bg-base-200'
              : ''} aria-disabled:cursor-not-allowed"
            onmousedown={(e) => e.preventDefault()}
            onmousemove={() => (active = i)}
            onclick={() => add(mod)}
          >
            <span class="shrink-0 font-semibold">{mod.moduleCode}</span>
            <span
              class="line-clamp-2 min-w-0 {available(mod)
                ? ''
                : 'text-base-content/70'}">{mod.title}</span
            >
            {#if addedCodes.has(mod.moduleCode)}
              <span class="ml-auto shrink-0 text-xs text-base-content/70"
                >Added</span
              >
            {:else if !offered(mod)}
              <span class="ml-auto shrink-0 text-xs text-base-content/70"
                >Not this semester</span
              >
            {/if}
          </li>
        {/each}
      {/if}
    </ul>
  {/if}
</div>
