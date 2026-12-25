<script lang="ts">
  import SearchBar from "#lib/components/SearchBar.svelte";
  import Clashes from "./Clashes.svelte";
  import ModuleTotals from "./ModuleTotals.svelte";
  import SelectedModuleList from "./SelectedModuleList.svelte";
  import { currentlySelectedMods } from "#lib/shared/shared.svelte.js";
  import ImportFromNusModsButton from "#lib/components/Buttons/ImportFromNusModsButton.svelte";
  import AddFromOtherTimetablesButton from "#lib/components/Buttons/AddFromOtherTimetablesButton.svelte";
  import type { LessonKey } from "#lib/types/db_raw_types.js";
  import { getRoomView } from "#lib/timetable/room_context.js";

  interface ModsSelectionComponentProps {
    acadYear: string;
    semester: number;
    timetable_id: string | undefined;
    timetable_name: string;
    user_favourite_color: string;
    /** Classes the viewer skips, which can't clash. */
    skipped: readonly LessonKey[];
  }

  let {
    acadYear,
    semester,
    timetable_id,
    timetable_name,
    user_favourite_color,
    skipped,
  }: ModsSelectionComponentProps = $props();

  const metaData = $derived(
    $currentlySelectedMods.find((x) => x.id === timetable_id)?.metaData ?? [],
  );
  const room = getRoomView();
</script>

<section aria-labelledby="your-modules" class="flex flex-col gap-2 max-lg:mt-4">
  <h2
    id="your-modules"
    class="flex flex-wrap items-baseline justify-between gap-x-2 pt-2"
  >
    <span class="font-semibold">Your modules</span>
    {#if metaData.length > 0}
      <ModuleTotals {metaData} {acadYear} />
    {/if}
  </h2>

  {#if room.canEdit}
    <SearchBar
      {user_favourite_color}
      {timetable_name}
      {acadYear}
      {semester}
      {timetable_id}
    />
  {/if}

  {#if metaData.length > 0}
    <Clashes {metaData} {acadYear} {semester} {skipped} />
    <SelectedModuleList {timetable_name} {acadYear} {timetable_id} />
  {:else}
    <p class="my-2 text-center text-sm text-base-content/80">No modules yet.</p>
    {#if room.canEdit}
      <div class="flex flex-col text-center">
        <ImportFromNusModsButton
          user_favourite_colour={user_favourite_color}
          acad_year={acadYear}
          {semester}
          current_timetable_id={timetable_id}
          {timetable_name}
        />
      </div>
      <div class="divider text-xs">or</div>
      <div class="w-full">
        <AddFromOtherTimetablesButton
          acad_year={acadYear}
          current_timetable_id={timetable_id}
          {timetable_name}
          {semester}
        />
      </div>
    {/if}
  {/if}
</section>
