<script lang="ts">
  import PageHeading from "#lib/components/PageHeading.svelte";
  import { refreshTimetableLists } from "#lib/shared/shared.svelte.js";
  import { timetableList } from "#lib/shared/timetable_list.svelte.js";
  import { get_shared_timetables } from "#lib/utils/db_operations.js";
  import LoadError from "#lib/components/UtilityComponents/LoadError.svelte";
  import TimetableListSkeleton from "#lib/components/UtilityComponents/TimetableListSkeleton.svelte";
  import mods_tgt_peek from "#lib/assets/mods_tgt_peek.png?enhanced";
  import TimetableList from "./TimetableList.svelte";

  const list = timetableList(get_shared_timetables);
</script>

<PageHeading title="Shared with me" />
<hr class="my-2 border-base-300" />
{#if list.loaded}
  {#if list.error}
    <LoadError message={list.error} onretry={refreshTimetableLists} />
  {:else if list.items.length === 0}
    <div class="flex flex-col items-center">
      <enhanced:img class="w-64" src={mods_tgt_peek} alt="" />
      <p>Nothing shared with you yet.</p>
      <p class="text-sm text-base-content/80">
        When a friend adds you to their timetable, it shows up here.
      </p>
    </div>
  {:else}
    <TimetableList
      availableTimetables={list.items}
      editing_allowed={false}
      deletion_allowed={false}
    ></TimetableList>
  {/if}
{:else}
  <TimetableListSkeleton />
{/if}
