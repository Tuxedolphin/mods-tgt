<script lang="ts">
  import { onDestroy, onMount } from "svelte";
  import GreetingComponent from "$lib/components/GreetingComponent.svelte";
  import ImportFromNUSMods from "$lib/components/ImportFromNUSMods.svelte";
  import {
    currentUserInformation,
    timetable_list_should_be_refreshed,
  } from "$lib/shared/shared.svelte";
  import CreateNewTimetableButton from "../../../lib/components/CreateNewTimetableButton.svelte";
  import LoadError from "$lib/components/UtilityComponents/LoadError.svelte";

  import type { Unsubscriber } from "svelte/store";
  import { get_timetables } from "$lib/utils/db_operations";
  import TimetableList from "../shared/TimetableList.svelte";
  import mods_tgt_thinking from "$lib/assets/mods_tgt_thinking.png?enhanced";
  import { CirclePlus, Import } from "@lucide/svelte";
  import type {
    SharedTimetableSummaryResponse,
    TimetableSummaryResponse,
  } from "$lib/types/db_raw_types";
  let availableTimetables: SharedTimetableSummaryResponse[] = $state([]);
  let loading = $state(false);
  let load_error = $state("");
  let unsubscribe_from_refresh: Unsubscriber;
  onMount(async () => {
    unsubscribe_from_refresh = timetable_list_should_be_refreshed.subscribe(
      async (should_be_refreshed) => {
        if (!should_be_refreshed) return;
        loading = true;
        load_error = "";
        const current_user = $state.snapshot($currentUserInformation);
        const timetable_request = await get_timetables();
        if (timetable_request.isErr()) {
          load_error = timetable_request.error;
        } else {
          const new_timetables: SharedTimetableSummaryResponse[] = [];
          timetable_request.value.forEach((x) => {
            new_timetables.push({
              academicYear: x.academicYear,
              createdAt: x.createdAt,
              id: x.id,
              name: x.name,
              semester: x.semester,
              profile: current_user,
            });
          });
          availableTimetables = new_timetables;
        }
        loading = false;

        timetable_list_should_be_refreshed.set(false);
      },
    );

    timetable_list_should_be_refreshed.set(true);
  });

  onDestroy(() => {
    if (unsubscribe_from_refresh) {
      unsubscribe_from_refresh();
    }
  });
</script>

{#if !loading}
    <div class="flex items-center justify-between mt-2">
      <GreetingComponent></GreetingComponent>
      <div class="flex gap-2">
        <CreateNewTimetableButton>
          <CirclePlus size={32}></CirclePlus>
        </CreateNewTimetableButton>
        <ImportFromNUSMods>
          <Import size={32} class="cursor-pointer"></Import>
        </ImportFromNUSMods>
      </div>
    </div>

    <hr class="my-2 h-px border-0 bg-gray-200" />

    {#if load_error}
      <LoadError
        message={load_error}
        onretry={() => timetable_list_should_be_refreshed.set(true)}
      />
    {:else if availableTimetables.length === 0}
      <div class="flex items-center flex-col">
        <enhanced:img
          class="w-64"
          src={mods_tgt_thinking}
          alt="Mods Together Logo"
        />
        <div>Seems a little lonely here, create a timetable?</div>

        <div class="flex flex-col py-4">
          <CreateNewTimetableButton>
            <button class="btn btn-primary w-full">Create a timetable!</button>
          </CreateNewTimetableButton>
          <div class="divider">OR</div>
          <ImportFromNUSMods>
            <button class="btn btn-primary">Import from NUS Mods! (Beta)</button
            >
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
  <div class="flex justify-center p-8">
    <span class="loading loading-spinner loading-lg" aria-label="Loading timetables"></span>
  </div>
{/if}
