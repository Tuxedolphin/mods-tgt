<script lang="ts">
  import type { Snippet } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import GenericDialog from "$lib/components/GenericDialog.svelte";
  import { create_timetable } from "$lib/utils/db_operations";
  import {
    format_AY_name,
    format_semester_name,
    planningDefaults,
  } from "$lib/utils/formatting_utils";

  const { children }: { children: Snippet } = $props();

  const id = $props.id();
  const defaults = planningDefaults();
  let dialog: HTMLDialogElement | undefined = $state();
  let name = $state("");
  let academicYear = $state(defaults.academicYear);
  let semester = $state(defaults.semester);
  let error = $state("");
  let busy = $state(false);

  function open() {
    name = "";
    error = "";
    dialog?.showModal();
  }

  async function create(event: SubmitEvent) {
    event.preventDefault();
    if (busy) return;
    busy = true;
    error = "";
    const created = await create_timetable({
      name: name.trim(),
      semester,
      academicYear,
      metaData: [],
    });
    busy = false;
    if (created.isErr()) {
      error = created.error;
      return;
    }
    dialog?.close();
    await goto(
      resolve("/(app)/planner/[timetable_id]", {
        timetable_id: created.value.id,
      }),
    );
  }
</script>

<!-- Callers pass a real button; this only catches its click -->
<!-- svelte-ignore a11y_click_events_have_key_events -->
<!-- svelte-ignore a11y_no_static_element_interactions -->
<div class="contents" onclick={open}>
  {@render children()}
</div>

<GenericDialog bind:dialog label="Create a timetable">
  <h3 class="text-lg font-bold">Create a timetable</h3>
  <form class="mt-4 flex flex-col gap-4" onsubmit={create}>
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
    <div class="grid grid-cols-2 gap-3">
      <div class="flex flex-col gap-1">
        <label for="{id}-year" class="text-sm font-medium">Academic year</label>
        <select id="{id}-year" class="select w-full" bind:value={academicYear}>
          {#each defaults.academicYears as year (year)}
            <option value={year}>{format_AY_name(year)}</option>
          {/each}
        </select>
      </div>
      <div class="flex flex-col gap-1">
        <label for="{id}-semester" class="text-sm font-medium">Semester</label>
        <select id="{id}-semester" class="select w-full" bind:value={semester}>
          {#each [1, 2, 3, 4] as number (number)}
            <option value={number}>{format_semester_name(number)}</option>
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
      <button type="submit" class="btn btn-primary" disabled={busy}>
        {#if busy}<span class="loading loading-xs loading-spinner"></span>{/if}
        Create
      </button>
    </div>
  </form>
</GenericDialog>
