<script lang="ts">
  import { displayName } from "#lib/utils/formatting_utils.js";
  import { Check, Link, UserMinus } from "@lucide/svelte";
  import { debounce } from "es-toolkit";
  import { onDestroy } from "svelte";
  import GenericDialog from "#lib/components/GenericDialog.svelte";
  import UserAvatarComponent from "#lib/components/Profile/UserAvatarComponent.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import { roomHub } from "#lib/stores/roomHub.js";
  import type {
    Profile,
    RoomProfile,
    RoomRole,
    RoomVisibility,
    TimetableResponse,
  } from "#lib/types/db_raw_types.js";
  import {
    format_room_role_to_string,
    format_room_visibility_to_string,
    get_room_visibility_description,
  } from "#lib/utils/frontend_utils.js";

  interface ShareTimetableDialogProps {
    timetable_metadata: TimetableResponse;
    room_visibility: RoomVisibility;
    base_timetable_id: string;
    profiles: RoomProfile[];
    share_tt_dialog: HTMLDialogElement | undefined;
  }
  let {
    timetable_metadata,
    profiles,
    base_timetable_id,
    room_visibility,
    share_tt_dialog = $bindable(),
  }: ShareTimetableDialogProps = $props();

  const id = $props.id();
  const VISIBILITIES: RoomVisibility[] = [
    "restricted",
    "publicView",
    "publicEdit",
  ];
  const ROLES: RoomRole[] = ["editor", "viewer"];

  const isOwner = $derived(
    profiles.find((p) => p.userId === $currentUserInformation.userId)?.role ===
      "owner",
  );
  const nameOf = (p: Profile) => displayName(p);

  // Shown here because toasts are behind an open dialog, out of reach
  let problem = $state("");

  // === Adding people ===
  let query = $state("");
  let results: Profile[] = $state([]);
  let searching = $state(false);
  let inviting = $state("");
  let invited = $state("");
  let latestSearch = 0;
  // People paste handles with the @ they see in the app
  const term = $derived(query.trim().replace(/^@/, ""));
  const MIN_TERM = 2;

  const search = debounce(async (term: string) => {
    const ticket = ++latestSearch;
    try {
      const found: Profile[] = await roomHub.invoke(
        "FindUsersByHandle",
        term,
        base_timetable_id,
      );
      // A slower reply for an older query mustn't replace newer results
      if (ticket === latestSearch) results = found;
    } catch (error) {
      if (ticket === latestSearch) problem = (error as Error).message;
    } finally {
      if (ticket === latestSearch) searching = false;
    }
  }, 300);
  onDestroy(() => search.cancel());

  function onQueryInput() {
    invited = "";
    if (term.length < MIN_TERM) {
      search.cancel();
      latestSearch++;
      results = [];
      searching = false;
      return;
    }
    searching = true;
    search(term);
  }

  async function invite(profile: Profile) {
    problem = "";
    inviting = profile.userId;
    try {
      await roomHub.invoke(
        "SetMemberRole",
        profile.userId,
        base_timetable_id,
        "editor",
      );
      invited = `${nameOf(profile)} can now edit this timetable.`;
      query = "";
      results = [];
    } catch (error) {
      problem = (error as Error).message;
    } finally {
      inviting = "";
    }
  }

  // === People with access and general access ===
  // A failed change puts the dropdown back, since the server didn't apply it
  async function setRole(profile: RoomProfile, select: HTMLSelectElement) {
    problem = "";
    const role = select.value as RoomRole;
    try {
      await roomHub.invoke(
        "SetMemberRole",
        profile.userId,
        base_timetable_id,
        role,
      );
    } catch (error) {
      select.value = profile.role;
      problem = (error as Error).message;
    }
  }

  async function remove(profile: RoomProfile) {
    problem = "";
    try {
      await roomHub.invoke(
        "RevokeMemberAccess",
        profile.userId,
        base_timetable_id,
      );
    } catch (error) {
      problem = (error as Error).message;
    }
  }

  async function setVisibility(select: HTMLSelectElement) {
    problem = "";
    const visibility = select.value as RoomVisibility;
    try {
      await roomHub.invoke(
        "UpdateRoomVisibility",
        base_timetable_id,
        visibility,
      );
    } catch (error) {
      select.value = room_visibility;
      problem = (error as Error).message;
    }
  }

  // === Link ===
  let copied = $state(false);
  async function copyLink() {
    problem = "";
    try {
      await navigator.clipboard.writeText(window.location.href);
      copied = true;
    } catch {
      problem = "Couldn't copy the link. Copy it from the address bar.";
    }
  }
</script>

<GenericDialog
  bind:dialog={share_tt_dialog}
  label="Share {timetable_metadata.name}"
  closeHandler={() => {
    copied = false;
    invited = "";
    problem = "";
    query = "";
    results = [];
  }}
>
  <h2 class="pr-8 text-lg font-semibold">Share “{timetable_metadata.name}”</h2>

  {#if isOwner}
    <section class="mt-4 flex flex-col gap-1">
      <label for="{id}-add" class="text-sm font-medium">Add people</label>
      <input
        id="{id}-add"
        type="search"
        class="input w-full"
        placeholder="Search by handle"
        autocomplete="off"
        aria-describedby="{id}-add-help"
        bind:value={query}
        oninput={onQueryInput}
      />
      <p id="{id}-add-help" class="text-xs text-base-content/80">
        Ask them for their handle; they'll see it by opening their picture in
        the top right. Yours is @{$currentUserInformation.handle}.
      </p>
      <div aria-live="polite">
        {#if searching}
          <p class="py-2 text-sm text-base-content/80">Searching…</p>
        {:else if results.length > 0}
          <ul class="mt-1 rounded-box border border-base-300">
            {#each results as profile (profile.userId)}
              <li class="flex items-center gap-3 p-2">
                <UserAvatarComponent user_info={profile} />
                <div class="min-w-0 flex-1 leading-tight">
                  <div class="truncate text-sm">{nameOf(profile)}</div>
                  <div class="truncate text-xs text-base-content/80">
                    @{profile.handle}
                  </div>
                </div>
                <button
                  type="button"
                  class="btn btn-sm"
                  disabled={inviting !== ""}
                  onclick={() => invite(profile)}
                >
                  {#if inviting === profile.userId}
                    <span class="loading loading-xs loading-spinner"></span>
                  {/if}
                  Add as editor
                </button>
              </li>
            {/each}
          </ul>
        {:else if term.length >= MIN_TERM}
          <p class="py-2 text-sm text-base-content/80">
            No one with that handle, or they already have access.
          </p>
        {:else if invited}
          <p class="py-2 text-sm text-success-text">{invited}</p>
        {/if}
      </div>
    </section>
  {/if}

  <section class="mt-5" aria-labelledby="{id}-people">
    <h3 id="{id}-people" class="text-sm font-medium">People with access</h3>
    <ul class="mt-1 max-h-60 overflow-y-auto">
      {#each profiles as profile (profile.userId)}
        <li class="flex items-center gap-3 py-2">
          <UserAvatarComponent user_info={profile} />
          <div class="min-w-0 flex-1 leading-tight">
            <div class="truncate text-sm">
              {nameOf(profile)}{profile.userId ===
              $currentUserInformation.userId
                ? " (you)"
                : ""}
            </div>
            {#if profile.handle}
              <div class="truncate text-xs text-base-content/80">
                @{profile.handle}
              </div>
            {/if}
          </div>
          {#if isOwner && profile.role !== "owner"}
            <select
              class="select w-28 select-sm"
              aria-label="Role for {nameOf(profile)}"
              value={profile.role}
              onchange={(e) => setRole(profile, e.currentTarget)}
            >
              {#each ROLES as role (role)}
                <option value={role}>{format_room_role_to_string(role)}</option>
              {/each}
            </select>
            <button
              type="button"
              class="btn btn-square btn-ghost btn-sm"
              aria-label="Remove {nameOf(profile)}"
              title="Remove {nameOf(profile)}"
              onclick={() => remove(profile)}><UserMinus size={16} /></button
            >
          {:else}
            <span class="text-sm text-base-content/80"
              >{format_room_role_to_string(profile.role)}</span
            >
          {/if}
        </li>
      {/each}
    </ul>
  </section>

  <section class="mt-5 flex flex-col gap-1">
    {#if isOwner}
      <label for="{id}-access" class="text-sm font-medium">General access</label
      >
      <select
        id="{id}-access"
        class="select w-full"
        aria-describedby="{id}-access-help"
        value={room_visibility}
        onchange={(e) => setVisibility(e.currentTarget)}
      >
        {#each VISIBILITIES as visibility (visibility)}
          <option value={visibility}
            >{format_room_visibility_to_string(visibility)}</option
          >
        {/each}
      </select>
    {:else}
      <h3 class="text-sm font-medium">General access</h3>
      <p class="text-sm">{format_room_visibility_to_string(room_visibility)}</p>
    {/if}
    <p id="{id}-access-help" class="text-xs text-base-content/80">
      {get_room_visibility_description(room_visibility)}
    </p>
  </section>

  <div role="alert" class="mt-4 text-sm text-error-text">{problem}</div>
  <div class="modal-action">
    <span role="status" class="sr-only">{copied ? "Link copied" : ""}</span>
    <button type="button" class="btn btn-primary" onclick={copyLink}>
      {#if copied}<Check size={16} /> Link copied{:else}<Link size={16} /> Copy link{/if}
    </button>
  </div>
</GenericDialog>
