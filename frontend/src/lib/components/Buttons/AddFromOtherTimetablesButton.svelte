<script lang="ts">
  import GenericDialog from "$lib/components/GenericDialog.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import type {
    TimetablePostTemplate,
    TimetableSummaryResponse,
  } from "$lib/types/db_raw_types";
  import { get_timetables } from "$lib/utils/db_operations";

  interface AddFromOtherTimetablesButtonProps {
    acad_year: string;
    semester: number;
    current_timetable_id: string | undefined;
    timetable_name: string;
  }
  const {
    acad_year,
    semester,
    current_timetable_id,
    timetable_name,
  }: AddFromOtherTimetablesButtonProps = $props();

  const id = $props.id();
  let dialog: HTMLDialogElement | undefined = $state();
  let choices: TimetableSummaryResponse[] | undefined = $state();
  let loadError = $state("");
  let selected = $state("");
  let busy = $state(false);

  async function open() {
    choices = undefined;
    loadError = "";
    dialog?.showModal();
    const result = await get_timetables();
    if (result.isErr()) {
      loadError = result.error;
      return;
    }
    // Only timetables for the same semester share class numbers
    choices = result.value.filter(
      (t) =>
        t.academicYear === acad_year &&
        t.semester === semester &&
        t.id !== current_timetable_id,
    );
    selected = choices[0]?.id ?? "";
  }

  async function copy(event: SubmitEvent) {
    event.preventDefault();
    if (busy || !selected) return;
    busy = true;
    try {
      if (!current_timetable_id) {
        const info_to_post: TimetablePostTemplate = {
          academicYear: acad_year,
          metaData: [],
          name: timetable_name,
          semester,
        };
        if (!(await roomHub.edit("CreateTimetable", info_to_post))) return;
      }
      // By now the prop holds the new timetable: the room sends it before CreateTimetable returns
      const copied = await roomHub.edit(
        "CopyTimetableTo",
        selected,
        current_timetable_id,
      );
      if (copied) dialog?.close();
    } finally {
      busy = false;
    }
  }
</script>

<button class="btn w-full btn-primary" onclick={open}
  >Copy from another timetable</button
>

<GenericDialog bind:dialog label="Copy from another timetable">
  <h3 class="text-lg font-bold">Copy from another timetable</h3>
  <p class="mt-1 text-sm text-base-content/80">
    Brings in the modules and classes from one of your timetables for the same
    semester.
  </p>
  <form class="mt-4 flex flex-col gap-4 text-left" onsubmit={copy}>
    {#if loadError}
      <p role="alert" class="text-sm text-error-text">
        Couldn't load your timetables: {loadError}
      </p>
    {:else if !choices}
      <div
        role="status"
        class="h-10 w-full skeleton"
        aria-label="Loading your timetables"
      ></div>
    {:else if choices.length === 0}
      <p class="text-sm">
        You don't have another timetable for this semester yet.
      </p>
    {:else}
      <div class="flex flex-col gap-1">
        <label for="{id}-source" class="text-sm font-medium">Timetable</label>
        <select id="{id}-source" class="select w-full" bind:value={selected}>
          {#each choices as choice (choice.id)}
            <option value={choice.id}
              >{choice.name} · created {new Date(
                choice.createdAt,
              ).toLocaleDateString()}</option
            >
          {/each}
        </select>
      </div>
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
        disabled={busy || !selected || !choices?.length}
      >
        {#if busy}<span class="loading loading-xs loading-spinner"></span>{/if}
        Copy
      </button>
    </div>
  </form>
</GenericDialog>
