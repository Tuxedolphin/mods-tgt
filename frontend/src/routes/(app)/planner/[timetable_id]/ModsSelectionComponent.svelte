<script lang="ts">
  import ToggleVisibilityComponent from "./ToggleVisibilityComponent.svelte";

  import SearchBar from "$lib/components/SearchBar.svelte";
  import { onMount } from "svelte";
  import SelectedModuleList from "./SelectedModuleList.svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import ImportFromNUSMods from "$lib/components/ImportFromNUSMods.svelte";
  import ImportFromNusModsButton from "$lib/components/Buttons/ImportFromNusModsButton.svelte";
  import AddFromOtherTimetablesButton from "$lib/components/Buttons/AddFromOtherTimetablesButton.svelte";
  import type {
    RoomProfile,
    RoomRole,
    RoomVisibility,
  } from "$lib/types/db_raw_types";
  import UserAvatarComponent from "$lib/components/Profile/UserAvatarComponent.svelte";
  import { default_colour_fallback } from "$lib/utils/formatting_utils";

  interface ModsSelectionComponentProps {
    acadYear: string;
    semester: number;
    timetable_id: string | undefined;

    timetable_name: string;
    is_friend: boolean;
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
    is_friend = false,
  }: ModsSelectionComponentProps = $props();

  let user_info = $derived(
    $currentlySelectedMods.find((x) => x.id === timetable_id),
  );
  let selected_user_mods_list = $derived(user_info?.metaData || []);

  let user_current_perms: "annon" | RoomRole = $derived(
    room_profiles.find((x) => x.userId === $currentUserInformation.userId)
      ?.role || "annon",
  );
</script>

<!-- Logic to Show Searchbar: -->
<!-- First Layer: Check for tt metadata-->
{#if is_friend}
  <div class="divider">
    <div
      class="flex items-center gap-2 {user_info?.profile.colour
        ? user_info?.profile.colour
        : default_colour_fallback} p-1 pr-3 rounded-full"
    >
      <UserAvatarComponent user_info={user_info?.profile}></UserAvatarComponent>
      <p>@{user_info?.profile.handle}'s Mod List</p>
      <ToggleVisibilityComponent profile={user_info?.profile!}
      ></ToggleVisibilityComponent>
    </div>
  </div>
{:else}
  <div class="divider">
    <div
      class="flex items-center gap-2 {$currentUserInformation.colour} p-1 pr-3 rounded-full"
    >
      <UserAvatarComponent></UserAvatarComponent>
      <div>Your Mod List</div>
    </div>
  </div>
{/if}

{#if visibility === "publicEdit" || user_current_perms === "owner" || user_current_perms === "editor"}
  <SearchBar
    {user_favourite_color}
    {timetable_name}
    {acadYear}
    {semester}
    {timetable_id}
  ></SearchBar>
{/if}

{#if selected_user_mods_list.length !== 0}
  <SelectedModuleList
    {visibility}
    {room_profiles}
    {timetable_name}
    {acadYear}
    {semester}
    {timetable_id}
    {is_friend}
  ></SelectedModuleList>
{:else}
  <div class="text-center">List is empty.</div>
  {#if !is_friend}
    {#if visibility === "publicEdit" || user_current_perms === "owner" || user_current_perms === "editor"}
      <div class="flex text-center flex-col">
        <ImportFromNusModsButton
          user_favourite_colour={user_favourite_color}
          acad_year={acadYear}
          {semester}
          current_timetable_id={timetable_id}
          timetable_name={$currentlySelectedMods[0].name}
        ></ImportFromNusModsButton>
      </div>
      <div class="divider">OR</div>
      <div class="w-full">
        <AddFromOtherTimetablesButton
          acad_year={acadYear}
          current_timetable_id={timetable_id}
          timetable_name={$currentlySelectedMods[0].name}
          {semester}
        ></AddFromOtherTimetablesButton>
      </div>
    {/if}
  {/if}
{/if}

{#if !is_friend}
  <div class="text-xs text-center py-2 italic">
    Your modules each get their own colour. In a shared room, you can colour
    lessons by person instead.
  </div>
{/if}
