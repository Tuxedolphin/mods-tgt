<script lang="ts">
  import GenericDialog from "$lib/components/GenericDialog.svelte";
  import NusModsLinkField from "$lib/components/NusModsLinkField.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import type { TimetablePostTemplate } from "$lib/types/db_raw_types";
  import { readShareLink } from "$lib/utils/nusmods_parser";

  interface ImportFromNusModsButtonProps {
    acad_year: string;
    semester: number;
    current_timetable_id: string | undefined;
    timetable_name: string;
    user_favourite_colour: string;
  }
  const {
    acad_year,
    current_timetable_id,
    timetable_name,
    semester,
    user_favourite_colour,
  }: ImportFromNusModsButtonProps = $props();

  let dialog: HTMLDialogElement | undefined = $state();
  let link = $state("");
  let busy = $state(false);

  const result = $derived(
    link.trim()
      ? readShareLink(link, user_favourite_colour, semester)
      : undefined,
  );

  async function importModules(event: SubmitEvent) {
    event.preventDefault();
    if (busy || !result?.isOk()) return;
    busy = true;
    try {
      const modules = result.value.modules;
      // Someone new to the room has no timetable in it until they add something
      const imported = current_timetable_id
        ? await roomHub.edit("UpdateTimetable", current_timetable_id, {
            Name: timetable_name,
            MetaData: modules,
          })
        : await roomHub.edit("CreateTimetable", {
            academicYear: acad_year,
            semester,
            name: timetable_name,
            metaData: modules,
          } satisfies TimetablePostTemplate);
      if (imported) dialog?.close();
    } finally {
      busy = false;
    }
  }
</script>

<button
  class="btn btn-primary"
  onclick={() => {
    link = "";
    dialog?.showModal();
  }}>Import from NUSMods</button
>

<GenericDialog bind:dialog label="Import from NUSMods">
  <h3 class="text-lg font-bold">Import from NUSMods</h3>
  <form class="mt-4 flex flex-col gap-4 text-left" onsubmit={importModules}>
    <NusModsLinkField bind:link {result} />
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
