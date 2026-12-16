<script lang="ts">
  import { CircleX, TriangleAlert } from "@lucide/svelte";
  import { onDestroy, untrack } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import DaysOfWeekHeader from "$lib/components/DaysOfWeekHeader.svelte";
  import Timeline from "$lib/components/Timeline.svelte";
  import TimetableComponent from "$lib/components/TimetableComponent.svelte";
  import {
    currentlySelectedMods,
    currentUserInformation,
    currentWorkingTimetable,
  } from "$lib/shared/shared.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import { notify } from "$lib/stores/toasts";
  import type {
    RoomInformation,
    RoomProfile,
    RoomVisibility,
    TimetableDetailedResponse,
    TimetableResponse,
  } from "$lib/types/db_raw_types";
  import { getTimetable } from "$lib/utils/format_db_information";
  import {
    format_AY_name,
    format_semester_name,
  } from "$lib/utils/formatting_utils";
  import type { PageProps } from "./$types";
  import ShareTimetableDialog from "./ShareTimetableDialog.svelte";
  import ModsSelectionComponent from "./ModsSelectionComponent.svelte";
  import FriendsMods from "./FriendsMods.svelte";
  import CurrentlyViewingDocumentComponent from "./CurrentlyViewingDocumentComponent.svelte";

  let is_timetable_loaded = $state(false);
  let profiles: RoomProfile[] = $state([]);
  let timetable_metadata: TimetableResponse = $state({
    academicYear: "",
    createdAt: "",
    id: "",
    metaData: [],
    name: "",
    semester: 0,
  });
  // svelte-ignore non_reactive_update
  let share_tt_dialog: HTMLDialogElement;
  let currentTimetableDisplay = $derived(
    getTimetable(
      timetable_metadata.academicYear,
      timetable_metadata.semester,
      $currentlySelectedMods,
    ),
  );

  let { params }: PageProps = $props();
  let user_tt: TimetableDetailedResponse | undefined = $state();

  let room_information: RoomInformation | undefined = $state();
  let visibility: RoomVisibility = $state("restricted");
  let error = $state("");
  const hubStatus = roomHub.status;

  function showRoom(room: RoomInformation) {
    room_information = room;
    visibility = room.visibility;
    profiles = room.members;
    timetable_metadata =
      room.timetables.find((t) => t.id === room.roomId) ?? room.timetables[0];
    showTimetables(room.timetables);
  }

  function showTimetables(timetables: TimetableDetailedResponse[]) {
    $currentlySelectedMods = timetables;
    user_tt = timetables.find(
      (t) => t.profile.userId === $currentUserInformation.userId,
    );
  }

  // Keyed on the route so moving from one planner link to another switches rooms
  $effect(() => {
    const room_id = params.timetable_id;
    untrack(() => void openRoom(room_id));
  });

  async function openRoom(room_id: string) {
    is_timetable_loaded = false;
    room_information = undefined;
    error = "";
    $currentWorkingTimetable.timetable_id = room_id;

    try {
      const room = await roomHub.join(room_id, {
        onRoomInformation: showRoom,
        onTimetables: showTimetables,
        onMembers: (members) => (profiles = members),
        onVisibility: (v) => (visibility = v),
        onRemoved: () => {
          notify.info(
            `You no longer have access to '${timetable_metadata.name}'.`,
          );
          goto(resolve("/(app)/home"));
        },
        onJoinFailed: (message) => {
          is_timetable_loaded = false;
          error = message;
        },
      });
      // A newer navigation may have replaced this room while it was joining
      if (room_id !== params.timetable_id) return;
      showRoom(room);
      is_timetable_loaded = true;
    } catch (e) {
      if (room_id === params.timetable_id) error = (e as Error).message;
    }
  }

  onDestroy(() => {
    void roomHub.disconnect();
    currentlySelectedMods.reset();
  });
</script>

{#if is_timetable_loaded && $hubStatus === "reconnecting"}
  <div role="status" class="alert alert-warning alert-soft mt-2">
    <span class="loading loading-spinner loading-sm"></span>
    <span>Connection lost. Reconnecting… Changes made now won't be saved.</span>
  </div>
{:else if is_timetable_loaded && $hubStatus === "disconnected"}
  <div role="alert" class="alert alert-error alert-soft mt-2">
    <span>You're offline. Changes can't be saved until you reconnect.</span>
    <button class="btn btn-sm" onclick={() => roomHub.reconnect()}
      >Reconnect</button
    >
  </div>
{/if}

{#if is_timetable_loaded}
  <div class="flex items-center justify-between gap-2 pt-2">
    <div class="flex min-w-0 flex-col">
      <h1 class="min-w-0 truncate text-lg font-semibold">
        {timetable_metadata.name}
      </h1>
      <h2 class="min-w-0 truncate text-xs uppercase opacity-60">
        {format_AY_name(timetable_metadata.academicYear)} - {format_semester_name(
          timetable_metadata.semester,
        )}
      </h2>
    </div>
    <!-- Profile View -->
    <div class="flex h-8 items-center gap-1">
      <CurrentlyViewingDocumentComponent {profiles}
      ></CurrentlyViewingDocumentComponent>
      <button class="btn btn-accent" onclick={() => share_tt_dialog.show()}>
        Share Timetable
      </button>
      <CircleX
        class="min-w-6"
        size={32}
        onclick={() => {
          goto(resolve("/(app)/home"));
        }}
      ></CircleX>
    </div>
  </div>
  <div class="flex-col flex py-1">
    <!-- This is the main timetable view -->
    <div class="flex-col lg:flex-row flex">
      <div class="flex flex-1 lg:w-[75%]">
        <Timeline></Timeline>
        <div class="flex-1 flex-col">
          <DaysOfWeekHeader
            acadYear={timetable_metadata.academicYear}
            semester={timetable_metadata.semester}
          ></DaysOfWeekHeader>
          <TimetableComponent
            room_profiles={profiles}
            {visibility}
            timetable_name={timetable_metadata.name}
            timetables={currentTimetableDisplay}
            acadYear={timetable_metadata.academicYear}
            semester={timetable_metadata.semester}
          ></TimetableComponent>
        </div>
      </div>

      <!-- This is the module seleciton view (your own) -->
      <div class="lg:w-[25%] lg:px-2">
        <ModsSelectionComponent
          room_profiles={profiles}
          is_friend={false}
          user_favourite_color={$currentUserInformation.colour!}
          timetable_name={timetable_metadata.name}
          {visibility}
          acadYear={timetable_metadata.academicYear}
          semester={timetable_metadata.semester}
          timetable_id={user_tt?.id}
        ></ModsSelectionComponent>
      </div>
    </div>
    {#if ((visibility === "publicEdit" || visibility === "publicView") && profiles.length > 0) || (visibility === "restricted" && profiles.length > 1)}
      <!-- This is your friend's modules: -->
      <div class="flex flex-col gap-2">
        <FriendsMods {visibility} room_profiles={profiles}></FriendsMods>
      </div>
    {/if}

    <div class="divider"></div>
  </div>
{/if}

{#if error}
  <div
    role="alert"
    class="w-full min-h-full text-center flex flex-col items-center gap-2 pt-8"
  >
    <TriangleAlert />
    <p>Couldn't open this timetable: {error}</p>
    <div class="flex gap-2">
      <button class="btn btn-sm" onclick={() => openRoom(params.timetable_id)}
        >Try again</button
      >
      <a class="btn btn-sm btn-ghost" href={resolve("/(app)/home")}
        >Back to your timetables</a
      >
    </div>
  </div>
{:else if !is_timetable_loaded}
  <div class="flex justify-center p-8">
    <span class="loading loading-spinner loading-lg" aria-label="Loading timetable"
    ></span>
  </div>
{/if}

{#if room_information}
  <ShareTimetableDialog
    room_visibility={visibility}
    base_timetable_id={params.timetable_id}
    {profiles}
    {timetable_metadata}
    bind:share_tt_dialog
  ></ShareTimetableDialog>
{/if}
