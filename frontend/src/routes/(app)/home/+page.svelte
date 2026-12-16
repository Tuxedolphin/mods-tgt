<script lang="ts">
  import GreetingComponent from "$lib/components/GreetingComponent.svelte";
  import ImportFromNUSMods from "$lib/components/ImportFromNUSMods.svelte";
  import {
    currentUserInformation,
    refreshTimetableLists,
  } from "$lib/shared/shared.svelte";
  import { timetableList } from "$lib/shared/timetable_list.svelte";
  import CreateNewTimetableButton from "$lib/components/CreateNewTimetableButton.svelte";
  import LoadError from "$lib/components/UtilityComponents/LoadError.svelte";
  import TimetableListSkeleton from "$lib/components/UtilityComponents/TimetableListSkeleton.svelte";
  import { get_timetables } from "$lib/utils/db_operations";
  import TimetableList from "../shared/TimetableList.svelte";
  import mods_tgt_thinking from "$lib/assets/mods_tgt_thinking.png?enhanced";
  import { CirclePlus, Import } from "@lucide/svelte";

  const list = timetableList(async () => {
    const result = await get_timetables();
    const profile = $state.snapshot($currentUserInformation);
    return result.map((all) => all.map((t) => ({ ...t, profile })));
  });
</script>

<svelte:head><title>Home · Mods Together</title></svelte:head>

{#if list.loaded}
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

  {#if list.error}
    <LoadError message={list.error} onretry={refreshTimetableLists} />
  {:else if list.items.length === 0}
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
      availableTimetables={list.items}
    ></TimetableList>
  {/if}
{:else}
  <TimetableListSkeleton />
{/if}
