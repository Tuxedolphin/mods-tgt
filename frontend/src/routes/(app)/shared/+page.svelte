<script lang="ts">
  import PageHeading from "$lib/components/PageHeading.svelte";
  import { untrack } from "svelte";
  import {
    refreshTimetableLists,
    timetableListVersion,
  } from "$lib/shared/shared.svelte";
  import { get_shared_timetables } from "$lib/utils/db_operations";
  import LoadError from "$lib/components/UtilityComponents/LoadError.svelte";
  import TimetableListSkeleton from "$lib/components/UtilityComponents/TimetableListSkeleton.svelte";
  import mods_tgt_peek from "$lib/assets/mods_tgt_peek.png?enhanced";
  import TimetableList from "./TimetableList.svelte";
  import type { SharedTimetableSummaryResponse } from "$lib/types/db_raw_types";

  let availableTimetables: SharedTimetableSummaryResponse[] = $state([]);
  let loaded = $state(false);
  let load_error = $state("");
  let latest = 0;

  async function load() {
    const ticket = ++latest;
    const result = await get_shared_timetables();
    if (ticket !== latest) return;
    if (result.isErr()) {
      load_error = result.error;
    } else {
      load_error = "";
      availableTimetables = [...result.value];
    }
    loaded = true;
  }

  $effect(() => {
    void $timetableListVersion;
    untrack(() => void load());
  });
</script>

<PageHeading title="Shared with me" />
<hr class="my-2 h-px border-0 bg-gray-200" />
{#if loaded}
  {#if load_error}
    <LoadError message={load_error} onretry={refreshTimetableLists} />
  {:else if availableTimetables.length === 0}
    <div class="flex flex-col items-center">
      <enhanced:img class="w-64" src={mods_tgt_peek} alt="" />
      <p>Nothing shared with you yet.</p>
      <p class="text-sm text-base-content/80">
        When a friend adds you to their timetable, it shows up here.
      </p>
    </div>
  {:else}
    <TimetableList
      {availableTimetables}
      editing_allowed={false}
      deletion_allowed={false}
    ></TimetableList>
  {/if}
{:else}
  <TimetableListSkeleton />
{/if}
