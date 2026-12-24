<script lang="ts">
  import { CalendarClock, Sparkles, TriangleAlert, X } from "@lucide/svelte";
  import { onDestroy, untrack } from "svelte";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import TimetableGrid from "#lib/components/Timetable/TimetableGrid.svelte";
  import TimetableSkeleton from "#lib/components/Timetable/TimetableSkeleton.svelte";
  import {
    chooseModState,
    currentlySelectedMods,
    currentUserInformation,
    currentWorkingTimetable,
    NO_CHOICE,
  } from "#lib/shared/shared.svelte.js";
  import { roomHub } from "#lib/stores/roomHub.js";
  import { notify } from "#lib/stores/toasts.js";
  import type {
    LessonKey,
    KeptTime,
    LessonChange,
    RoomInformation,
    RoomProfile,
    RoomVisibility,
    TimetableDetailedResponse,
    TimetableResponse,
  } from "#lib/types/db_raw_types.js";
  import {
    displayName,
    format_AY_name,
    format_semester_name,
  } from "#lib/utils/formatting_utils.js";
  import type { PageProps } from "./$types";
  import ShareTimetableDialog from "./ShareTimetableDialog.svelte";
  import { canEditRoom } from "#lib/timetable/permissions.js";
  import { movedKey, withChanges } from "#lib/timetable/better_fit.js";
  import { get_fit_preferences } from "#lib/utils/db_operations.js";
  import { setRoomView } from "#lib/timetable/room_context.js";
  import { hasClass } from "#lib/timetable/slots.js";
  import { moduleColours, withDistinctColours } from "#lib/timetable/week.js";
  import ModsSelectionComponent from "./ModsSelectionComponent.svelte";
  import BetterFitPanel from "./BetterFitPanel.svelte";
  import KeptTimesDialog from "./KeptTimesDialog.svelte";
  import FriendsMods from "./FriendsMods.svelte";
  import CurrentlyViewingDocumentComponent from "./CurrentlyViewingDocumentComponent.svelte";

  let is_timetable_loaded = $state(false);
  /** Decided on opening, so the page doesn't rearrange itself as the first module goes in. */
  let startsEmpty = $state(false);
  /** The viewer's classes that Better fit ignores, so they aren't warned about either. */
  let skipped: LessonKey[] = $state([]);
  let profiles: RoomProfile[] = $state([]);
  let timetable_metadata: TimetableResponse = $state({
    academicYear: "",
    createdAt: "",
    id: "",
    metaData: [],
    name: "",
    semester: 0,
  });
  const roomColours = $derived(
    new Map(
      $currentlySelectedMods.map((t) => [t.profile.userId, t.profile.colour]),
    ),
  );
  const people = $derived(
    profiles.map((p) => ({
      ...p,
      colour: roomColours.get(p.userId) ?? p.colour,
    })),
  );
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
    get keptTimes() {
      return keptTimes;
    },
  });
  let keptTimes: KeptTime[] = $state([]);
  let kept_times_dialog: HTMLDialogElement | undefined = $state();

  let betterFit: "closed" | "open" | "latest" = $state("closed");
  /** Counts openings, so "See it" loads a newer suggestion over the one on screen. */
  let betterFitOpening = $state(0);
  let preview = $state<LessonChange[] | null>(null);
  const previewed = $derived(
    preview
      ? withChanges(currentTimetableDisplay, preview)
      : currentTimetableDisplay,
  );
  const moved = $derived(
    preview
      ? new Set(
          preview.map((c) =>
            movedKey(c.timetableId, c.moduleCode, c.lessonType),
          ),
        )
      : undefined,
  );

  function openBetterFit(how: "open" | "latest") {
    $chooseModState = NO_CHOICE;
    betterFit = how;
    betterFitOpening++;
  }

  let error = $state("");
  const hubStatus = roomHub.status;

  function showRoom(room: RoomInformation) {
    room_information = room;
    visibility = room.visibility;
    profiles = room.members;
    keptTimes = room.keptTimes;
    showTimetables(room.timetables);
  }

  function showTimetables(timetables: TimetableDetailedResponse[]) {
    // The server sends the main timetable first; it gives the page its name and semester
    timetable_metadata = timetables[0];
    $currentlySelectedMods = withDistinctColours(timetables);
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
    betterFit = "closed";
    skipped = [];
    error = "";
    $currentWorkingTimetable.timetable_id = room_id;

    try {
      const room = await roomHub.join(room_id, {
        onRoomInformation: showRoom,
        onTimetables: showTimetables,
        onMembers: (members) => (profiles = members),
        onVisibility: (v) => (visibility = v),
        onKeptTimes: (k) => (keptTimes = k),
        onBetterFit: (userId) => {
          if (userId === $currentUserInformation.userId) return;
          const finder = profiles.find((p) => p.userId === userId);
          notify.info(
            `${finder ? displayName(finder) : "Someone"} found a better fit for everyone.`,
            { label: "See it", run: () => openBetterFit("latest") },
          );
        },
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
      startsEmpty = !!user_tt && user_tt.metaData.length === 0;
      is_timetable_loaded = true;
      const preferences = await get_fit_preferences(room_id);
      if (room_id === params.timetable_id && preferences.isOk()) {
        skipped = preferences.value?.recorded ?? [];
      }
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
  <div class="flex flex-wrap items-center justify-between gap-2 pt-2">
    <div class="flex min-w-0 flex-1 flex-col">
      <h1 class="min-w-0 truncate text-2xl font-semibold">
        {timetable_metadata.name}
      </h1>
      <h2 class="min-w-0 truncate text-sm text-base-content/80">
        {format_AY_name(timetable_metadata.academicYear)} · {format_semester_name(
          timetable_metadata.semester,
        )}
      </h2>
    </div>
    <div class="flex gap-2 max-md:order-last max-md:w-full max-md:*:flex-1">
      {#if canEdit && currentTimetableDisplay.some( (t) => t.metaData.some(hasClass) )}
        <button
          type="button"
          class="btn gap-1.5"
          aria-expanded={betterFit !== "closed"}
          onclick={() =>
            betterFit === "closed"
              ? openBetterFit("open")
              : (betterFit = "closed")}
          ><Sparkles size={16} aria-hidden="true" /> Better fit</button
        >
      {/if}
      {#if canEdit || keptTimes.length > 0}
        <button
          type="button"
          class="btn gap-1.5"
          onclick={() => kept_times_dialog?.showModal()}
          ><CalendarClock size={16} aria-hidden="true" /> Keep free</button
        >
      {/if}
    </div>
    <!-- Profile View -->
    <div class="flex h-8 items-center gap-1">
      <CurrentlyViewingDocumentComponent profiles={people}
      ></CurrentlyViewingDocumentComponent>
      <button
        class="btn btn-primary"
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
          timetables={previewed}
          {moved}
          onkepttimes={() => kept_times_dialog?.showModal()}
          acadYear={timetable_metadata.academicYear}
          semester={timetable_metadata.semester}
        />
      </div>

      <!-- On a phone the panel goes above the timetable it changes or that has nothing in it yet -->
      <div
        class="lg:w-[25%] lg:px-2 {betterFit === 'closed' && !startsEmpty
          ? ''
          : 'max-lg:order-first max-lg:mb-4'}"
      >
        {#if betterFit !== "closed"}
          {#key betterFitOpening}
            <BetterFitPanel
              roomId={params.timetable_id}
              timetables={currentTimetableDisplay}
              showLatest={betterFit === "latest"}
              onpreview={(changes) => (preview = changes)}
              onskip={(classes) => (skipped = classes)}
              onclose={() => (betterFit = "closed")}
            />
          {/key}
        {:else}
          <ModsSelectionComponent
            user_favourite_color={$currentUserInformation.colour!}
            timetable_name={timetable_metadata.name}
            acadYear={timetable_metadata.academicYear}
            semester={timetable_metadata.semester}
            timetable_id={user_tt?.id}
            {skipped}
          ></ModsSelectionComponent>
        {/if}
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
      <a class="btn btn-sm" href={resolve("/(app)/home")}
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
  <KeptTimesDialog bind:dialog={kept_times_dialog} />
  <ShareTimetableDialog
    room_visibility={visibility}
    base_timetable_id={params.timetable_id}
    profiles={people}
    {timetable_metadata}
    bind:share_tt_dialog
  ></ShareTimetableDialog>
{/if}
