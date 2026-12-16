<script lang="ts">
  import { untrack } from "svelte";
  import GreetingComponent from "$lib/components/GreetingComponent.svelte";
  import ImportFromNUSMods from "$lib/components/ImportFromNUSMods.svelte";
  import {
    currentUserInformation,
    refreshTimetableLists,
    timetableListVersion,
  } from "$lib/shared/shared.svelte";
  import CreateNewTimetableButton from "$lib/components/CreateNewTimetableButton.svelte";
  import LoadError from "$lib/components/UtilityComponents/LoadError.svelte";
  import TimetableListSkeleton from "$lib/components/UtilityComponents/TimetableListSkeleton.svelte";
  import { get_timetables } from "$lib/utils/db_operations";
  import TimetableList from "../shared/TimetableList.svelte";
  import mods_tgt_thinking from "$lib/assets/mods_tgt_thinking.png?enhanced";
  import { CirclePlus, Import } from "@lucide/svelte";
  import type { SharedTimetableSummaryResponse } from "$lib/types/db_raw_types";

  let availableTimetables: SharedTimetableSummaryResponse[] = $state([]);
  // The list stays up while it reloads, so focus returned by a dialog isn't lost
  let loaded = $state(false);
  let load_error = $state("");
  let latest = 0;

  async function load() {
    const ticket = ++latest;
    const result = await get_timetables();
    if (ticket !== latest) return;
    if (result.isErr()) {
      load_error = result.error;
    } else {
      load_error = "";
      const profile = $state.snapshot($currentUserInformation);
      availableTimetables = result.value.map((t) => ({ ...t, profile }));
    }
    loaded = true;
  }

  $effect(() => {
    void $timetableListVersion;
    untrack(() => void load());
  });
</script>

<svelte:head><title>Home · Mods Together</title></svelte:head>

{#if loaded}
  <div class="mt-2 flex items-center justify-between gap-2">
    <div class="min-w-0"><GreetingComponent></GreetingComponent></div>
    <!-- Short visible labels on phones; the hidden words keep the full name for screen readers -->
    <div class="flex shrink-0 gap-2">
      <ImportFromNUSMods>
        <button class="btn btn-ghost btn-sm sm:btn-md">
          <Import size={20} aria-hidden="true" />
          Import<span class="sr-only sm:not-sr-only">&nbsp;from NUSMods</span>
        </button>
      </ImportFromNUSMods>
      <CreateNewTimetableButton>
        <button class="btn btn-primary btn-sm sm:btn-md">
          <CirclePlus size={20} aria-hidden="true" />
          New<span class="sr-only sm:not-sr-only">&nbsp;timetable</span>
        </button>
      </CreateNewTimetableButton>
    </div>
  </div>

  <hr class="my-2 border-base-300" />

  {#if load_error}
    <LoadError message={load_error} onretry={refreshTimetableLists} />
  {:else if availableTimetables.length === 0}
    <div class="flex flex-col items-center">
      <enhanced:img class="w-64" src={mods_tgt_thinking} alt="" />
      <div>
        No timetables yet. Create one, or import your NUSMods timetable.
      </div>

      <div class="flex flex-col py-4">
        <CreateNewTimetableButton>
          <button class="btn w-full btn-primary">Create a timetable</button>
        </CreateNewTimetableButton>
        <div class="divider">OR</div>
        <ImportFromNUSMods>
          <button class="btn btn-outline">Import from NUSMods</button>
        </ImportFromNUSMods>
      </div>
    </div>
  {:else}
    <TimetableList
      deletion_allowed={true}
      editing_allowed={true}
      {availableTimetables}
    ></TimetableList>
  {/if}
{:else}
  <TimetableListSkeleton />
{/if}
