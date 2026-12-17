<script lang="ts">
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import {
    currentWorkingTimetable,
    refreshTimetableLists,
    currentUserInformation,
  } from "#lib/shared/shared.svelte.js";
  import {
    delete_timetable_by_id,
    rename_tt_by_id,
  } from "#lib/utils/db_operations.js";
  import {
    format_AY_name,
    format_semester_name,
  } from "#lib/utils/formatting_utils.js";
  import { Pencil, Trash2 } from "@lucide/svelte";
  import GenericDialog from "#lib/components/GenericDialog.svelte";
  import { notify } from "#lib/stores/toasts.js";
  import type { SharedTimetableSummaryResponse } from "#lib/types/db_raw_types.js";

  let selected_timetable_name = $state("");
  let selected_timetable_id = $state("");
  let new_tt_name = $state("");
  let edit_error = $state("");
  let deletion_dialog: HTMLDialogElement | undefined = $state();
  let busy = $state(false);
  let editing_dialog: HTMLDialogElement | undefined = $state();
  interface TimetableListProps {
    editing_allowed: boolean;
    deletion_allowed: boolean;
    availableTimetables: SharedTimetableSummaryResponse[];
  }

  let {
    availableTimetables,
    editing_allowed = true,
    deletion_allowed = true,
  }: TimetableListProps = $props();

  const plannerLink = (timetable_id: string) =>
    resolve("/(app)/planner/[timetable_id]", { timetable_id });
</script>

{#snippet actions(timetable: SharedTimetableSummaryResponse)}
  {#if editing_allowed}
    <button
      class="btn btn-square btn-ghost"
      aria-label="Rename {timetable.name}"
      title="Rename"
      onclick={(e) => {
        e.stopPropagation();
        selected_timetable_name = timetable.name;
        selected_timetable_id = timetable.id;
        new_tt_name = timetable.name;
        edit_error = "";
        editing_dialog?.showModal();
      }}
    >
      <Pencil size={20} />
    </button>
  {/if}
  {#if deletion_allowed}
    <button
      class="btn btn-square btn-ghost hover:text-error-text"
      aria-label="Delete {timetable.name}"
      title="Delete"
      onclick={(e) => {
        e.stopPropagation();
        selected_timetable_name = timetable.name;
        selected_timetable_id = timetable.id;
        deletion_dialog?.showModal();
      }}
    >
      <Trash2 size={20} />
    </button>
  {/if}
{/snippet}

{#snippet owner(timetable: SharedTimetableSummaryResponse)}
  {timetable.profile.userId === $currentUserInformation.userId
    ? "You"
    : `@${timetable.profile.handle}`}
{/snippet}

<!-- Phones: one card per timetable -->
<ul class="flex flex-col gap-2 md:hidden">
  {#each availableTimetables as timetable (timetable.id)}
    <li class="card bg-base-100 card-border">
      <div class="card-body flex-row items-center gap-2 p-3">
        <a class="min-w-0 flex-1" href={plannerLink(timetable.id)}>
          <p class="truncate font-semibold">{timetable.name}</p>
          <p class="text-sm text-base-content/80">
            {format_AY_name(timetable.academicYear)} · {format_semester_name(
              timetable.semester,
            )} · {@render owner(timetable)}
          </p>
        </a>
        {@render actions(timetable)}
      </div>
    </li>
  {/each}
</ul>

<!-- Larger screens: a table -->
<div class="hidden md:block">
  <table class="table">
    <thead>
      <tr class="text-base-content/80">
        <th>Name</th>
        <th>Academic year</th>
        <th>Semester</th>
        <th class="hidden lg:table-cell">Created</th>
        <th>Owner</th>
        {#if editing_allowed || deletion_allowed}<th
            ><span class="sr-only">Actions</span></th
          >{/if}
      </tr>
    </thead>
    <tbody>
      {#each availableTimetables as timetable (timetable.id)}
        <!-- The name is the keyboard-accessible link; the row click is a mouse shortcut -->
        <tr
          class="cursor-pointer hover:bg-base-300"
          onclick={(e) => {
            if (!(e.target as Element).closest("a, button"))
              goto(plannerLink(timetable.id));
          }}
        >
          <td
            ><a class="font-medium link-hover" href={plannerLink(timetable.id)}
              >{timetable.name}</a
            ></td
          >
          <td>{format_AY_name(timetable.academicYear)}</td>
          <td>{format_semester_name(timetable.semester)}</td>
          <td class="hidden lg:table-cell">
            {new Date(timetable.createdAt).toLocaleDateString(undefined, {
              dateStyle: "medium",
            })}
          </td>
          <td>{@render owner(timetable)}</td>
          {#if editing_allowed || deletion_allowed}
            <td
              ><div class="flex justify-end gap-1">
                {@render actions(timetable)}
              </div></td
            >
          {/if}
        </tr>
      {/each}
    </tbody>
  </table>
</div>

<!-- Deletion -->
<GenericDialog
  bind:dialog={deletion_dialog}
  role="alertdialog"
  label="Delete timetable"
>
  <h3 class="text-lg font-bold">Delete “{selected_timetable_name}”?</h3>
  <p class="py-4">
    Anyone you shared it with loses access too, along with the classes they
    added to it. This can't be undone.
  </p>

  <div class="modal-action">
    <!-- In a modal, focus should start on the safe choice (MDN <dialog>) -->
    <!-- svelte-ignore a11y_autofocus -->
    <button class="btn" autofocus onclick={() => deletion_dialog?.close()}
      >Cancel</button
    >
    <button
      class="btn btn-error"
      disabled={busy}
      onclick={async () => {
        busy = true;
        const deleted = await delete_timetable_by_id(selected_timetable_id);
        busy = false;
        deletion_dialog?.close();
        if (deleted.isErr()) {
          notify.error(deleted.error);
          return;
        }
        // The Planner tab reopens the last timetable, which no longer exists
        if ($currentWorkingTimetable.timetable_id === selected_timetable_id) {
          currentWorkingTimetable.reset();
        }
        notify.success(`Deleted “${selected_timetable_name}”.`);
        refreshTimetableLists();
      }}
      >{#if busy}<span class="loading loading-xs loading-spinner"></span>{/if}
      Delete</button
    >
  </div>
</GenericDialog>

<!-- Editing -->
<GenericDialog bind:dialog={editing_dialog} label="Rename timetable">
  <form
    method="dialog"
    onsubmit={async (e) => {
      e.preventDefault();
      if (busy) return;
      edit_error = "";
      busy = true;
      const edit = await rename_tt_by_id(
        selected_timetable_id,
        new_tt_name.trim(),
      );
      busy = false;
      if (edit.isErr()) {
        edit_error = edit.error;
        return;
      }
      editing_dialog?.close();
      refreshTimetableLists();
    }}
  >
    <h3 class="text-lg font-bold">Rename “{selected_timetable_name}”</h3>
    <!-- svelte-ignore a11y_autofocus -->
    <label class="floating-label mt-4">
      <span>New name</span>
      <input
        class="input w-full"
        bind:value={new_tt_name}
        maxlength="100"
        autofocus
        required
      />
    </label>
    <p class="text-error-text" role="alert">{edit_error}</p>
    <div class="modal-action">
      <button type="button" class="btn" onclick={() => editing_dialog?.close()}
        >Cancel</button
      >
      <button class="btn btn-primary" disabled={busy}>Rename</button>
    </div>
  </form>
</GenericDialog>
