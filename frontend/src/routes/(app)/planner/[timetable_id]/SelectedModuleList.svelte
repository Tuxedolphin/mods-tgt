<script lang="ts">
  import { X } from "@lucide/svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
    grid_colour_mode,
  } from "$lib/shared/shared.svelte";
  import { canEditRoom } from "$lib/timetable/permissions";
  import { moduleColours } from "$lib/timetable/week";
  import type { RoomProfile, RoomVisibility } from "$lib/types/db_raw_types";
  import { getFullModInfo } from "$lib/utils/fetch_from_cache";
  import { saveModules, withoutModule } from "$lib/timetable/modules";
  import { notify } from "$lib/stores/toasts";

  interface SelectedModuleListProps {
    acadYear: string;
    semester: number;
    timetable_id: string | undefined;
    timetable_name: string;
    room_profiles: RoomProfile[];
    visibility: RoomVisibility;
    /** Codes only, as chips: for other people's timetables below the grid. */
    compact?: boolean;
  }

  const {
    timetable_id,
    acadYear,
    semester,
    timetable_name,
    room_profiles,
    visibility,
    compact = false,
  }: SelectedModuleListProps = $props();

  const timetable = $derived(
    $currentlySelectedMods.find((x) => x.id === timetable_id),
  );
  // The same colours as the grid, which colours modules across the whole room
  const colours = $derived(
    moduleColours(
      $currentlySelectedMods.filter(
        (t) => t.academicYear === acadYear && t.semester === semester,
      ),
    ),
  );
  const moduleCodes = $derived([
    ...new Set(timetable?.metaData.map((m) => m.moduleCode)),
  ]);
  const canEdit = $derived(
    canEditRoom(visibility, room_profiles, $currentUserInformation.userId),
  );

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
        : `${timetable.profile.username ?? timetable.profile.handle ?? "their"}'s`;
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
      class="size-3 shrink-0 rounded-sm ring-1 ring-neutral-900/20 {colours.get(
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
        class="badge gap-1.5 badge-outline font-medium {canEdit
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
        {#if canEdit}
          <button
            type="button"
            class="btn btn-circle size-5 min-h-0 btn-ghost btn-xs"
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
          <div class="text-sm font-semibold">{code}</div>
          {#await getFullModInfo(code, acadYear)}
            <div class="mt-1 h-3 w-3/4 skeleton"></div>
          {:then info}
            <div class="truncate text-xs text-base-content/80">
              {info.title}
            </div>
          {:catch}
            <!-- The grid already reports modules NUSMods couldn't load -->
          {/await}
        </div>
        {#if canEdit}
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
