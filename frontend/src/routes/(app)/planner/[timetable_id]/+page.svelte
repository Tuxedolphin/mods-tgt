<script lang="ts">
  import { TriangleAlert, X } from "@lucide/svelte";
  import { onDestroy, untrack } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import TimetableGrid from "$lib/components/Timetable/TimetableGrid.svelte";
  import TimetableSkeleton from "$lib/components/Timetable/TimetableSkeleton.svelte";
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
  import {
    format_AY_name,
    format_semester_name,
  } from "$lib/utils/formatting_utils";
  import type { PageProps } from "./$types";
  import ShareTimetableDialog from "./ShareTimetableDialog.svelte";
  import { canEditRoom } from "$lib/timetable/permissions";
  import { setRoomView } from "$lib/timetable/room_context";
  import { moduleColours } from "$lib/timetable/week";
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
  let share_tt_dialog: HTMLDialogElement | undefined = $state();
  let currentTimetableDisplay = $derived(
    $currentlySelectedMods.filter(
      (t) =>
        t.academicYear === timetable_metadata.academicYear &&
        t.semester === timetable_metadata.semester,
    ),
  );

  let { params }: PageProps = $props();
  let user_tt: TimetableDetailedResponse | undefined = $state();

  let room_information: RoomInformation | undefined = $state();
  let visibility: RoomVisibility = $state("restricted");
  const canEdit = $derived(
    canEditRoom(visibility, profiles, $currentUserInformation.userId),
  );
  const colours = $derived(moduleColours(currentTimetableDisplay));
  setRoomView({
    get canEdit() {
      return canEdit;
    },
    get colours() {
      return colours;
    },
  });
  let error = $state("");
  const hubStatus = roomHub.status;

  function showRoom(room: RoomInformation) {
    room_information = room;
    visibility = room.visibility;
    profiles = room.members;
    showTimetables(room.timetables);
  }

  function showTimetables(timetables: TimetableDetailedResponse[]) {
    // The server sends the main timetable first; it gives the page its name and semester
    timetable_metadata = timetables[0];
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

<svelte:head>
  <title>{timetable_metadata.name || "Planner"} · Mods Together</title>
</svelte:head>

{#if is_timetable_loaded && $hubStatus === "reconnecting"}
  <div role="status" class="mt-2 alert alert-soft alert-warning">
    <span class="loading loading-sm loading-spinner"></span>
    <span>Connection lost. Reconnecting… Changes made now won't be saved.</span>
  </div>
{:else if is_timetable_loaded && $hubStatus === "disconnected"}
  <div role="alert" class="mt-2 alert alert-soft alert-error">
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
      <h2 class="min-w-0 truncate text-sm text-base-content/80">
        {format_AY_name(timetable_metadata.academicYear)} · {format_semester_name(
          timetable_metadata.semester,
        )}
      </h2>
    </div>
    <!-- Profile View -->
    <div class="flex h-8 items-center gap-1">
      <CurrentlyViewingDocumentComponent {profiles}
      ></CurrentlyViewingDocumentComponent>
      <button
        class="btn btn-accent"
        onclick={() => share_tt_dialog?.showModal()}
      >
        Share
      </button>
      <a
        class="btn btn-circle btn-ghost"
        href={resolve("/(app)/home")}
        aria-label="Close and go back to your timetables"
        title="Close"><X /></a
      >
    </div>
  </div>
  <div class="flex flex-col py-1">
    <!-- This is the main timetable view -->
    <div class="flex flex-col lg:flex-row">
      <div class="min-w-0 flex-1 lg:w-[75%]">
        <TimetableGrid
          timetable_name={timetable_metadata.name}
          timetables={currentTimetableDisplay}
          acadYear={timetable_metadata.academicYear}
          semester={timetable_metadata.semester}
        />
      </div>

      <div class="lg:w-[25%] lg:px-2">
        <ModsSelectionComponent
          user_favourite_color={$currentUserInformation.colour!}
          timetable_name={timetable_metadata.name}
          acadYear={timetable_metadata.academicYear}
          semester={timetable_metadata.semester}
          timetable_id={user_tt?.id}
        ></ModsSelectionComponent>
      </div>
    </div>
    <FriendsMods />
  </div>
{/if}

{#if error}
  <div
    role="alert"
    class="flex min-h-full w-full flex-col items-center gap-2 pt-8 text-center"
  >
    <TriangleAlert />
    <p>Couldn't open this timetable: {error}</p>
    <div class="flex gap-2">
      <button class="btn btn-sm" onclick={() => openRoom(params.timetable_id)}
        >Try again</button
      >
      <a class="btn btn-ghost btn-sm" href={resolve("/(app)/home")}
        >Back to your timetables</a
      >
    </div>
  </div>
{:else if !is_timetable_loaded}
  <!-- Mirrors the loaded layout so nothing jumps when the room arrives -->
  <div role="status" aria-label="Loading timetable" class="pt-2">
    <div class="flex items-center justify-between gap-2">
      <div class="flex flex-col gap-1.5">
        <div class="h-5 w-40 skeleton"></div>
        <div class="h-3 w-28 skeleton"></div>
      </div>
      <div class="h-10 w-20 skeleton"></div>
    </div>
    <div class="flex flex-col gap-4 py-3 lg:flex-row">
      <div class="lg:w-[75%]"><TimetableSkeleton /></div>
      <div class="flex flex-col gap-2 lg:w-[25%] lg:px-2">
        <div class="h-5 w-28 skeleton"></div>
        <div class="h-10 w-full skeleton"></div>
        <div class="h-40 w-full skeleton"></div>
      </div>
    </div>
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
