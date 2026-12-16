<script lang="ts">
  import SearchBar from "$lib/components/SearchBar.svelte";
  import SelectedModuleList from "./SelectedModuleList.svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import ImportFromNusModsButton from "$lib/components/Buttons/ImportFromNusModsButton.svelte";
  import AddFromOtherTimetablesButton from "$lib/components/Buttons/AddFromOtherTimetablesButton.svelte";
  import type { RoomProfile, RoomVisibility } from "$lib/types/db_raw_types";
  import { canEditRoom } from "$lib/timetable/permissions";

  interface ModsSelectionComponentProps {
    acadYear: string;
    semester: number;
    timetable_id: string | undefined;
    timetable_name: string;
    user_favourite_color: string;
    room_profiles: RoomProfile[];
    visibility: RoomVisibility;
  }

  let {
    acadYear,
    semester,
    timetable_id,
    visibility,
    timetable_name,
    user_favourite_color,
    room_profiles,
  }: ModsSelectionComponentProps = $props();

  const moduleCount = $derived(
    new Set(
      $currentlySelectedMods
        .find((x) => x.id === timetable_id)
        ?.metaData.map((m) => m.moduleCode),
    ).size,
  );
  const canEdit = $derived(
    canEditRoom(visibility, room_profiles, $currentUserInformation.userId),
  );
</script>

<section aria-labelledby="your-modules" class="flex flex-col gap-2">
  <h2 id="your-modules" class="flex items-baseline justify-between pt-2">
    <span class="font-semibold">Your modules</span>
    {#if moduleCount > 0}
      <span class="text-xs text-base-content/80">{moduleCount}</span>
    {/if}
  </h2>

  {#if canEdit}
    <SearchBar
      {user_favourite_color}
      {timetable_name}
      {acadYear}
      {semester}
      {timetable_id}
    />
  {/if}

  {#if moduleCount > 0}
    <SelectedModuleList
      {visibility}
      {room_profiles}
      {timetable_name}
      {acadYear}
      {semester}
      {timetable_id}
    />
  {:else}
    <p class="my-2 text-center text-sm text-base-content/80">No modules yet.</p>
    {#if canEdit}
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
