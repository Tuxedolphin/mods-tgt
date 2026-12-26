<script lang="ts">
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
    displayName,
    format_AY_name,
    format_semester_name,
  } from "#lib/utils/formatting_utils.js";
  import { Pencil, Trash2 } from "@lucide/svelte";
  import PaperWeek from "#lib/components/Timetable/PaperWeek.svelte";
  import GenericDialog from "#lib/components/GenericDialog.svelte";
  import { notify } from "#lib/stores/toasts.js";
  import type { TimetableOverviewResponse } from "#lib/types/db_raw_types.js";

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
    availableTimetables: TimetableOverviewResponse[];
  }

  let {
    availableTimetables,
    editing_allowed = true,
    deletion_allowed = true,
  }: TimetableListProps = $props();

  const plannerLink = (timetable_id: string) =>
    resolve("/(app)/planner/[timetable_id]", { timetable_id });

  // The semester being planned comes first
  const semesters = $derived(
    [
      ...Map.groupBy(
        availableTimetables,
        (t) => `${t.academicYear} ${t.semester}`,
      ),
    ].sort(([a], [b]) => b.localeCompare(a)),
  );

  const MAX_NAMES = 2;
  /** Everyone else in it: "with Ana, Ben and 2 more". */
  function company({ timetables }: TimetableOverviewResponse): string {
    const names = timetables
      .filter((t) => t.profile.userId !== $currentUserInformation.userId)
      .map((t) => displayName(t.profile));
    if (names.length === 0) return "Just you so far";
    const more = names.length - MAX_NAMES;
    return `with ${new Intl.ListFormat("en").format(
      more > 0 ? [...names.slice(0, MAX_NAMES), `${more} more`] : names,
    )}`;
  }
</script>

{#snippet actions(timetable: TimetableOverviewResponse)}
  {#if editing_allowed}
    <button
      class="btn btn-square btn-ghost btn-sm"
      aria-label="Rename {timetable.name}"
      title="Rename"
      onclick={() => {
        selected_timetable_name = timetable.name;
        selected_timetable_id = timetable.id;
        new_tt_name = timetable.name;
        edit_error = "";
        editing_dialog?.showModal();
      }}
    >
      <Pencil size={18} />
    </button>
  {/if}
  {#if deletion_allowed}
    <button
      class="btn btn-square btn-ghost btn-sm hover:text-error-text"
      aria-label="Delete {timetable.name}"
      title="Delete"
      onclick={() => {
        selected_timetable_name = timetable.name;
        selected_timetable_id = timetable.id;
        deletion_dialog?.showModal();
      }}
    >
      <Trash2 size={18} />
    </button>
  {/if}
{/snippet}

{#each semesters as [semester, timetables] (semester)}
  <section class="mb-10" aria-labelledby="semester-{semester}">
    <h2 id="semester-{semester}" class="mb-3 text-lg font-semibold">
      {format_semester_name(timetables[0].semester)},
      {format_AY_name(timetables[0].academicYear)}
    </h2>
    <ul
      class="grid grid-cols-2 gap-x-4 gap-y-6 md:grid-cols-3 md:gap-x-6 xl:grid-cols-4"
    >
      {#each timetables as timetable (timetable.id)}
        <li class="flex min-w-0 flex-col">
          <a
            class="group rounded-box focus-visible:outline-2 focus-visible:outline-offset-4"
            href={plannerLink(timetable.id)}
          >
            <PaperWeek timetables={timetable.timetables} />
            <span class="mt-1 block truncate font-display font-medium"
              >{timetable.name}</span
            >
          </a>
          <div class="flex items-start justify-between gap-1">
            <p class="line-clamp-2 min-w-0 text-sm text-base-content/80">
              {company(timetable)}
            </p>
            {#if editing_allowed || deletion_allowed}
              <div class="-mt-1 flex shrink-0">
                {@render actions(timetable)}
              </div>
            {/if}
          </div>
        </li>
      {/each}
    </ul>
  </section>
{/each}

<!-- Deletion -->
<GenericDialog
  bind:dialog={deletion_dialog}
  role="alertdialog"
  label="Delete timetable"
>
  <h2 class="text-lg font-semibold">Delete “{selected_timetable_name}”?</h2>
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
    <h2 class="text-lg font-semibold">Rename “{selected_timetable_name}”</h2>
    <!-- svelte-ignore a11y_autofocus -->
    <label class="mt-4 flex flex-col gap-1">
      <span class="text-sm font-medium">New name</span>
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
