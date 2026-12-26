<script lang="ts">
  import { X } from "@lucide/svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
    grid_colour_mode,
  } from "#lib/shared/shared.svelte.js";
  import { getRoomView } from "#lib/timetable/room_context.js";
  import { hasClass } from "#lib/timetable/slots.js";
  import { semesterLessons } from "#lib/timetable/week.js";
  import { getFullModInfo } from "#lib/utils/fetch_from_cache.js";
  import {
    isTaught,
    saveModules,
    withClasses,
    withFirstClasses,
    withoutModule,
    withTeaching,
  } from "#lib/timetable/modules.js";
  import type { RawLesson } from "#lib/types/modules.js";
  import { notify } from "#lib/stores/toasts.js";
  import { displayName } from "#lib/utils/formatting_utils.js";

  interface SelectedModuleListProps {
    acadYear: string;
    timetable_id: string | undefined;
    timetable_name: string;
    /** Codes only, as chips: for other people's timetables below the grid. */
    compact?: boolean;
  }

  const {
    timetable_id,
    acadYear,
    timetable_name,
    compact = false,
  }: SelectedModuleListProps = $props();

  const timetable = $derived(
    $currentlySelectedMods.find((x) => x.id === timetable_id),
  );
  const moduleCodes = $derived([
    ...new Set(timetable?.metaData.map((m) => m.moduleCode)),
  ]);
  const room = getRoomView();

  const teaches = (code: string) => isTaught(timetable?.metaData ?? [], code);

  const listedOnly = (code: string) =>
    !timetable?.metaData.some((m) => m.moduleCode === code && hasClass(m));

  async function addClasses(moduleCode: string, lessons: readonly RawLesson[]) {
    if (!timetable_id) return;
    await saveModules(timetable_id, timetable_name, (metaData) =>
      withFirstClasses(metaData, moduleCode, lessons),
    );
  }

  async function toggleTeaching(moduleCode: string) {
    const id = timetable_id;
    if (!id || !timetable) return;
    const teaching = !teaches(moduleCode);
    const before = timetable.metaData.filter(
      (m) => m.moduleCode === moduleCode,
    );
    let lessons;
    try {
      lessons = semesterLessons(
        await getFullModInfo(moduleCode, acadYear),
        timetable.semester,
      );
    } catch {
      notify.error(
        `Couldn't load ${moduleCode} from NUSMods. Please try again.`,
      );
      return;
    }
    const saved = await saveModules(id, timetable_name, (metaData) =>
      withTeaching(metaData, moduleCode, lessons, teaching),
    );
    if (!saved) return;
    if (teaching) {
      notify.info(
        `You're a TA for ${moduleCode}. Click one of its classes to add or drop the ones you teach.`,
      );
      return;
    }
    notify.info(`You're no longer a TA for ${moduleCode}.`, {
      label: "Undo",
      run: () =>
        void saveModules(id, timetable_name, (metaData) =>
          withClasses(metaData, moduleCode, before),
        ),
    });
  }

  // One tap removes a module, possibly from a friend's timetable, so it can be taken back
  async function remove(moduleCode: string) {
    const id = timetable_id;
    if (!id || !timetable) return;
    // Put back only this module's classes, so edits made since aren't overwritten
    const removed = timetable.metaData.filter(
      (m) => m.moduleCode === moduleCode,
    );
    const owner =
      timetable.profile.userId === $currentUserInformation.userId
        ? "your"
        : `${displayName(timetable.profile, undefined, "their")}'s`;
    const saved = await saveModules(id, timetable_name, (metaData) =>
      withoutModule(metaData, moduleCode),
    );
    if (!saved) return;
    notify.info(`Removed ${moduleCode} from ${owner} timetable.`, {
      label: "Undo",
      run: () =>
        void saveModules(id, timetable_name, (metaData) =>
          metaData.some((m) => m.moduleCode === moduleCode)
            ? [...metaData]
            : [...metaData, ...removed],
        ),
    });
  }
</script>

{#snippet swatch(code: string)}
  {#if timetable && $grid_colour_mode === "module"}
    <span
      class="size-3 shrink-0 rounded-sm ring-1 ring-neutral-900/20 {room.colours.get(
        code,
      )}"
      aria-hidden="true"
    ></span>
  {/if}
{/snippet}

{#if compact}
  <ul class="flex flex-wrap gap-1.5">
    {#each moduleCodes as code (code)}
      <li
        class="badge gap-1.5 badge-outline font-display font-medium {room.canEdit
          ? 'pr-0.5'
          : ''}"
      >
        {@render swatch(code)}
        {#await getFullModInfo(code, acadYear)}
          {code}
        {:then info}
          <span title={info.title}>{code}</span>
        {:catch}
          {code}
        {/await}
        {#if teaches(code)}(TA){/if}
        {#if room.canEdit}
          <button
            type="button"
            class="btn btn-circle size-6 min-h-0 btn-ghost btn-xs"
            aria-label="Remove {code}"
            title="Remove {code}"
            onclick={() => remove(code)}><X size={12} /></button
          >
        {/if}
      </li>
    {/each}
  </ul>
{:else}
  <ul class="divide-y divide-base-300 rounded-box border border-base-300">
    {#each moduleCodes as code (code)}
      <li class="flex items-center gap-2 py-2 pr-1 pl-3">
        {@render swatch(code)}
        <div class="min-w-0 flex-1">
          <div class="font-display text-sm font-medium">{code}</div>
          {#await getFullModInfo(code, acadYear)}
            <div class="mt-1 h-3 w-3/4 skeleton"></div>
          {:then info}
            <div class="truncate text-xs text-base-content/80">
              {info.title}
            </div>
            {#if listedOnly(code)}
              {@const lessons = semesterLessons(info, timetable?.semester ?? 0)}
              {#if lessons.length === 0}
                <div class="text-xs text-base-content/80">
                  No class times on NUSMods
                </div>
              {:else}
                <div class="text-xs">Class times are out on NUSMods</div>
                {#if room.canEdit}
                  <button
                    type="button"
                    class="btn mt-1 btn-xs"
                    onclick={() => addClasses(code, lessons)}
                    >Add {code} classes</button
                  >
                {/if}
              {/if}
            {/if}
          {:catch}
            <!-- The grid already reports modules NUSMods couldn't load -->
          {/await}
        </div>
        {#if room.canEdit}
          {#if !listedOnly(code)}
            <button
              type="button"
              class="btn btn-sm {teaches(code) ? 'btn-primary' : 'btn-ghost'}"
              aria-label="I'm a TA for {code}"
              aria-pressed={teaches(code)}
              title="I'm a TA for {code}"
              onclick={() => toggleTeaching(code)}>TA</button
            >
          {/if}
          <button
            type="button"
            class="btn btn-square btn-ghost btn-sm"
            aria-label="Remove {code}"
            title="Remove {code}"
            onclick={() => remove(code)}><X size={16} /></button
          >
        {/if}
      </li>
    {/each}
  </ul>
{/if}
