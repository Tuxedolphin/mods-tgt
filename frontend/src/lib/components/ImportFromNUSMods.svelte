<script lang="ts">
  import type { Snippet } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import GenericDialog from "$lib/components/GenericDialog.svelte";
  import NusModsLinkField from "$lib/components/NusModsLinkField.svelte";
  import {
    currentUserInformation,
    refreshTimetableLists,
  } from "$lib/shared/shared.svelte";
  import {
    create_empty_timetable,
    put_timetable_by_id,
  } from "$lib/utils/db_operations";
  import {
    default_colour_fallback,
    format_AY_name,
    planningDefaults,
  } from "$lib/utils/formatting_utils";
  import { readShareLink } from "$lib/utils/nusmods_parser";

  const { children }: { children: Snippet } = $props();

  const id = $props.id();
  const defaults = planningDefaults();
  let dialog: HTMLDialogElement | undefined = $state();
  let name = $state("");
  let academicYear = $state(defaults.academicYear);
  let link = $state("");
  let error = $state("");
  let busy = $state(false);

  const result = $derived(
    link.trim()
      ? readShareLink(
          link,
          $currentUserInformation.colour ?? default_colour_fallback,
        )
      : undefined,
  );

  function open() {
    name = link = error = "";
    dialog?.showModal();
  }

  async function importTimetable(event: SubmitEvent) {
    event.preventDefault();
    if (busy || !result?.isOk()) return;
    const { semester, modules } = result.value;
    busy = true;
    error = "";
    try {
      const created = await create_empty_timetable(
        name.trim(),
        semester,
        academicYear,
      );
      if (created.isErr()) {
        error = created.error;
        return;
      }
      const timetable = created.value;
      const imported = await put_timetable_by_id(timetable.id, {
        academicYear,
        createdAt: timetable.createdAt,
        id: timetable.id,
        name: timetable.name,
        metaData: modules,
        semester,
      });
      if (imported.isErr()) {
        // The empty timetable exists already, so show it in the list
        refreshTimetableLists();
        error = `The timetable was created, but its modules couldn't be added: ${imported.error}`;
        return;
      }
      dialog?.close();
      await goto(
        resolve("/(app)/planner/[timetable_id]", {
          timetable_id: timetable.id,
        }),
      );
    } finally {
      busy = false;
    }
  }
</script>

<!-- Callers pass a real button; this only catches its click -->
<!-- svelte-ignore a11y_click_events_have_key_events -->
<!-- svelte-ignore a11y_no_static_element_interactions -->
<div class="contents" onclick={open}>
  {@render children()}
</div>

<GenericDialog bind:dialog label="Import from NUSMods">
  <h3 class="text-lg font-bold">Import from NUSMods</h3>
  <form class="mt-4 flex flex-col gap-4" onsubmit={importTimetable}>
    <NusModsLinkField bind:link {result} />
    <div class="grid gap-3 sm:grid-cols-2">
      <div class="flex flex-col gap-1">
        <label for="{id}-name" class="text-sm font-medium">Name</label>
        <input
          id="{id}-name"
          class="input w-full"
          placeholder="e.g. Year 2, semester 1"
          maxlength="100"
          required
          bind:value={name}
        />
      </div>
      <div class="flex flex-col gap-1">
        <label for="{id}-year" class="text-sm font-medium">Academic year</label>
        <select id="{id}-year" class="select w-full" bind:value={academicYear}>
          {#each defaults.academicYears as year (year)}
            <option value={year}>{format_AY_name(year)}</option>
          {/each}
        </select>
      </div>
    </div>

    {#if error}
      <p role="alert" class="text-sm text-error-text">{error}</p>
    {/if}

    <div class="modal-action mt-0">
      <button
        type="button"
        class="btn btn-ghost"
        onclick={() => dialog?.close()}>Cancel</button
      >
      <button
        type="submit"
        class="btn btn-primary"
        disabled={busy || !result?.isOk()}
      >
        {#if busy}<span class="loading loading-xs loading-spinner"></span>{/if}
        Import
      </button>
    </div>
  </form>
</GenericDialog>
