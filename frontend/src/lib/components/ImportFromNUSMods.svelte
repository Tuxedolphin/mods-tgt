<script lang="ts">
  import { Import } from "@lucide/svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import {
    currentUserInformation,
    timetable_list_should_be_refreshed,
  } from "$lib/shared/shared.svelte";
  import {
    create_empty_timetable,
    put_timetable_by_id,
  } from "$lib/utils/db_operations";
  import {
    format_AY_name,
    format_semester_name,
  } from "$lib/utils/formatting_utils";
  import { parse_mods_link } from "$lib/utils/nusmods_parser";
  import GenericDialog from "../../routes/(app)/GenericDialog.svelte";

  // svelte-ignore non_reactive_update
  // oxlint-disable-next-line no-unassigned-vars
  let dialog: HTMLDialogElement;
  let timetable_name = $state("");
  let error = $state("");
  let save_error = $state("");
  let sucess_text = $state("");
  let second_click = $state(false);
  let academic_year = $state("2026-2027");
  let share_link = $state("");
  let { children } = $props();
  async function create_new_empty_timetable() {
    error = save_error = "";
    const parsed_result = parse_mods_link(
      share_link,
      $currentUserInformation.colour!,
    );

    if (parsed_result.isErr()) {
      error = parsed_result.error;
      return;
    }

    const { mods_info, semester_no, no_mods_detected } = parsed_result.value;

    // The first click only previews what was detected; the second one saves
    if (!second_click) {
      second_click = true;
      sucess_text = `Managed to detect ${no_mods_detected} mods for ${format_semester_name(semester_no)} (${format_AY_name(academic_year)})`;
      return;
    }

    const created = await create_empty_timetable(
      timetable_name,
      semester_no,
      academic_year,
    );
    if (created.isErr()) {
      save_error = created.error;
      return;
    }

    const timetable = created.value;
    const imported = await put_timetable_by_id(timetable.id, {
      academicYear: academic_year,
      createdAt: timetable.createdAt,
      id: timetable.id,
      name: timetable.name,
      metaData: mods_info,
      semester: semester_no,
    });
    if (imported.isErr()) {
      // The empty timetable exists already, so show it in the list
      timetable_list_should_be_refreshed.set(true);
      save_error = `The timetable was created, but its modules couldn't be added: ${imported.error}`;
      return;
    }

    reset();
    dialog.close();
    goto(
      resolve("/(app)/planner/[timetable_id]", { timetable_id: timetable.id }),
    );
  }

  function reset() {
    error = save_error = sucess_text = "";
    second_click = false;
  }
</script>

<!-- Callers pass a real button; this only catches its click -->
<!-- svelte-ignore a11y_click_events_have_key_events -->
<!-- svelte-ignore a11y_no_static_element_interactions -->
<div class="contents" onclick={() => dialog.showModal()}>
  {@render children()}
</div>

<GenericDialog
  bind:dialog
  closeHandler={() => {
    reset();
  }}
>
  <h3 class="text-lg font-bold">Import from NUSMods! (Beta)</h3>

  <h3 class="text-error">
    Importing from NUSMods Share Link is currently work in progress, please
    check any errors after the import is complete!
  </h3>
  <p class="py-4">Name your timetable:</p>
  <input class="input" bind:value={timetable_name} />

  <p class="py-4">Choose AY (Make sure your AY Matches the one in NUSMods!)</p>
  <select class="select" bind:value={academic_year}>
    <option>2026-2027</option>
    <option>2025-2026</option>
    <option>2024-2025</option>
  </select>

  <p class="py-4">Paste NUS Mods Share Link:</p>
  <input class="input" bind:value={share_link} />
  {#if error}
    <div class="text-error">
      <p>Error reading share link:</p>
      <p>Problem: {error}</p>
      <p>
        Do also note that this feature is currently work in progress. It may
        have issues reading certain NUSMods Share links.
      </p>
    </div>
  {/if}

  {#if save_error}
    <p class="text-error">{save_error}</p>
  {/if}

  {#if sucess_text}
    <div class="text-success">
      <p>Share link is valid!</p>
      <p>{sucess_text}</p>
      <p>Click on Create timetable again to confirm!</p>
    </div>
  {/if}

  <div class="modal-action">
    <!-- if there is a button in form, it will close the modal -->
    <button class="btn btn-primary" onclick={() => create_new_empty_timetable()}
      >Create timetable</button
    >
    <button
      class="btn btn-error"
      onclick={() => {
        reset();

        dialog.close();
      }}>Cancel</button
    >
  </div>
</GenericDialog>
