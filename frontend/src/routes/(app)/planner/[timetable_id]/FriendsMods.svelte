<script lang="ts">
  import { Plus } from "@lucide/svelte";
  import { SvelteSet } from "svelte/reactivity";
  import UserAvatarComponent from "#lib/components/Profile/UserAvatarComponent.svelte";
  import SearchBar from "#lib/components/SearchBar.svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
  } from "#lib/shared/shared.svelte.js";
  import { getRoomView } from "#lib/timetable/room_context.js";
  import {
    default_colour_fallback,
    displayName,
  } from "#lib/utils/formatting_utils.js";
  import Clashes from "./Clashes.svelte";
  import ModuleTotals from "./ModuleTotals.svelte";
  import SelectedModuleList from "./SelectedModuleList.svelte";

  const friends = $derived(
    $currentlySelectedMods.filter(
      (x) => x.profile.userId !== $currentUserInformation.userId,
    ),
  );
  const room = getRoomView();
  // Adding for someone else is rare, so each search box stays closed until asked for
  const adding = new SvelteSet<string>();
</script>

{#if friends.length > 0}
  <section aria-labelledby="others-modules" class="mt-6">
    <h2 id="others-modules" class="mb-2 text-lg font-semibold">
      Everyone else
    </h2>
    <ul class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
      {#each friends as timetable (timetable.id)}
        {@const profile = timetable.profile}
        <li class="flex flex-col gap-2 rounded-box border border-base-300 p-3">
          <div class="flex items-center gap-2">
            <UserAvatarComponent user_info={profile} size={32} />
            <div class="min-w-0 flex-1 leading-tight">
              <div class="truncate text-sm font-medium">
                {displayName(profile)}
              </div>
              {#if profile.handle}
                <div class="truncate text-xs text-base-content/80">
                  @{profile.handle}
                </div>
              {/if}
            </div>
            {#if room.canEdit}
              <button
                type="button"
                class="btn btn-ghost btn-sm"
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
            <ModuleTotals
              metaData={timetable.metaData}
              acadYear={timetable.academicYear}
            />
            <Clashes
              metaData={timetable.metaData}
              acadYear={timetable.academicYear}
              semester={timetable.semester}
            />
            <SelectedModuleList
              compact
              timetable_name={timetable.name}
              acadYear={timetable.academicYear}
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
