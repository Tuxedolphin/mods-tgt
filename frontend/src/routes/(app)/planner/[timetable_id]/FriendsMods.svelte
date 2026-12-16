<script lang="ts">
  import { Plus } from "@lucide/svelte";
  import { SvelteSet } from "svelte/reactivity";
  import UserAvatarComponent from "$lib/components/Profile/UserAvatarComponent.svelte";
  import SearchBar from "$lib/components/SearchBar.svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import { canEditRoom } from "$lib/timetable/permissions";
  import type { RoomProfile, RoomVisibility } from "$lib/types/db_raw_types";
  import { default_colour_fallback } from "$lib/utils/formatting_utils";
  import SelectedModuleList from "./SelectedModuleList.svelte";

  interface FriendsModsProps {
    visibility: RoomVisibility;
    room_profiles: RoomProfile[];
  }
  let { room_profiles, visibility }: FriendsModsProps = $props();

  const friends = $derived(
    $currentlySelectedMods.filter(
      (x) => x.profile.userId !== $currentUserInformation.userId,
    ),
  );
  const canEdit = $derived(
    canEditRoom(visibility, room_profiles, $currentUserInformation.userId),
  );
  // Adding for someone else is rare, so each search box stays closed until asked for
  const adding = new SvelteSet<string>();
</script>

{#if friends.length > 0}
  <section aria-labelledby="others-modules" class="mt-6">
    <h2 id="others-modules" class="mb-2 font-semibold">Everyone else</h2>
    <ul class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
      {#each friends as timetable (timetable.id)}
        {@const profile = timetable.profile}
        <li class="flex flex-col gap-2 rounded-box border border-base-300 p-3">
          <div class="flex items-center gap-2">
            <span
              class="rounded-full p-0.5 {profile.colour ??
                default_colour_fallback}"
            >
              <UserAvatarComponent user_info={profile} size={28} />
            </span>
            <div class="min-w-0 flex-1 leading-tight">
              <div class="truncate text-sm font-medium">
                {profile.username ?? profile.handle}
              </div>
              {#if profile.handle}
                <div class="truncate text-xs text-base-content/80">
                  @{profile.handle}
                </div>
              {/if}
            </div>
            {#if canEdit}
              <button
                type="button"
                class="btn btn-ghost btn-xs"
                aria-expanded={adding.has(timetable.id)}
                onclick={() =>
                  adding.has(timetable.id)
                    ? adding.delete(timetable.id)
                    : adding.add(timetable.id)}
              >
                <Plus size={14} />
                {adding.has(timetable.id) ? "Done" : "Add module"}
              </button>
            {/if}
          </div>
          {#if adding.has(timetable.id)}
            <SearchBar
              user_favourite_color={profile.colour ?? default_colour_fallback}
              timetable_name={timetable.name}
              acadYear={timetable.academicYear}
              semester={timetable.semester}
              timetable_id={timetable.id}
            />
          {/if}
          {#if timetable.metaData.length > 0}
            <SelectedModuleList
              compact
              {visibility}
              {room_profiles}
              timetable_name={timetable.name}
              acadYear={timetable.academicYear}
              semester={timetable.semester}
              timetable_id={timetable.id}
            />
          {:else}
            <p class="text-xs text-base-content/80">No modules yet.</p>
          {/if}
        </li>
      {/each}
    </ul>
  </section>
{/if}
