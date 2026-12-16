<script lang="ts">
  import UserAvatarComponent from "$lib/components/Profile/UserAvatarComponent.svelte";
  import { currentUserInformation } from "$lib/shared/shared.svelte";
  import type {
    Profile,
    RoomInformation,
    RoomProfile,
    RoomRole,
    RoomVisibility,
    TimetableResponse,
  } from "$lib/types/db_raw_types";
  import {
    format_room_role_to_string,
    format_room_visibility_to_string,
    get_room_visibility_description,
  } from "$lib/utils/frontend_utils";
  import { debounce } from "es-toolkit";
  import GenericDialog from "../../GenericDialog.svelte";
  import { roomHub } from "$lib/stores/roomHub";
  import { notify } from "$lib/stores/toasts";
  import { Check, ChevronDown, Edit2, Pencil } from "@lucide/svelte";
  import { onMount } from "svelte";

  let copy_text = $state("Copy Link!");
  let handle_name = $state("");
  let user_handle_results = $state([] as FrontendProfile[]);
  let popover_list = $state([] as HTMLUListElement[]);
  let visibility_popover: HTMLUListElement;
  interface FrontendProfile extends Profile {
    loading: boolean;
  }

  interface ShareTimetableDialogProps {
    timetable_metadata: TimetableResponse;
    room_visibility: RoomVisibility;
    base_timetable_id: string;
    profiles: RoomProfile[];
    share_tt_dialog: HTMLDialogElement;
  }
  let {
    timetable_metadata,
    profiles,
    base_timetable_id,
    room_visibility,
    share_tt_dialog = $bindable(),
  }: ShareTimetableDialogProps = $props();

  async function change_member_role(
    handle: string,
    role: RoomRole,
    on_failure: () => void,
    on_success: () => void,
  ) {
    try {
      await roomHub.invoke("SetMemberRole", handle, base_timetable_id, role);
      on_success();
    } catch (error) {
      notify.error((error as Error).message);
      on_failure();
    }
  }

  async function change_visibility(
    visibility: RoomVisibility,
    on_failure: () => void,
    on_success: () => void,
  ) {
    try {
      await roomHub.invoke("UpdateRoomVisibility", base_timetable_id, visibility);
      on_success();
    } catch (error) {
      notify.error((error as Error).message);
      on_failure();
    }
  }

  async function remove_member(
    handle: string,
    on_failure: () => void,
    on_success: () => void,
  ) {
    try {
      await roomHub.invoke("RevokeMemberAccess", handle, base_timetable_id);
      on_success();
    } catch (error) {
      notify.error((error as Error).message);
      on_failure();
    }
  }

  const search_for_member = debounce(async (handle: string) => {
    try {
      user_handle_results = await roomHub.invoke(
        "FindUsersByHandle",
        handle,
        base_timetable_id,
      );
    } catch (error) {
      notify.error((error as Error).message);
      return;
    }
    for (let i = 0; i < user_handle_results.length; i++) {
      const element = user_handle_results[i];
      element.loading = false;
    }
  }, 500);
</script>

<GenericDialog
  bind:dialog={share_tt_dialog}
  closeHandler={() => (copy_text = "Copy Link!")}
>
  <h1 class=" text-xl font-bold">Share "{timetable_metadata.name}"</h1>
  <fieldset class="fieldset">
    <label class="label" for="name">Search for users by their handle:</label>
    <input
      type="text"
      id="name"
      class="input w-full"
      placeholder="Name"
      bind:value={handle_name}
      oninput={(new_text) => {
        search_for_member(handle_name);
      }}
    />
    <p class="label">
      Handle can be found at the top right corner. Your handle is @{$currentUserInformation.handle}
    </p>

    <ul class="list bg-base-100 rounded-box shadow-md overflow-auto max-h-28">
      {#each user_handle_results as profile}
        <li class="list-row">
          <div>
            <UserAvatarComponent user_info={profile}></UserAvatarComponent>
          </div>

          <div>
            <div>{profile.username}</div>
            <div class="text-xs font-semibold opacity-60">
              @{profile.handle}
            </div>
          </div>

          <div>
            <button
              class="btn {profile.loading ? 'btn-ghost' : ''}"
              onclick={async () => {
                profile.loading = true;
                change_member_role(
                  profile.userId,
                  "editor",
                  () => {
                    profile.loading = false;
                  },
                  () => {
                    profile.loading = false;
                    user_handle_results = [];
                    handle_name = "";
                  },
                );
              }}
            >
              {profile.loading ? "Inviting..." : "Invite"}
            </button>
          </div>
        </li>
      {/each}
    </ul>
  </fieldset>
  <h1 class=" font-bold">People with Access:</h1>
  <ul class="list bg-base-100 rounded-box shadow-md overflow-auto max-h-48">
    {#each profiles as profile, i}
      <li class="list-row">
        <div>
          <UserAvatarComponent user_info={profile}></UserAvatarComponent>
        </div>

        <div>
          <div>{profile.username}</div>
          <div class="text-xs font-semibold opacity-60">
            @{profile.handle}
          </div>
        </div>

        <div>
          <ul
            class="dropdown menu w-52 rounded-box bg-base-100 shadow-sm"
            popover
            id="popover-{profile.handle}"
            style="position-anchor:--anchor-{profile.handle}"
            bind:this={popover_list[i]}
          >
            {#each ["editor", "viewer"] as role}
              <li>
                <!-- svelte-ignore a11y_click_events_have_key_events -->
                <!-- svelte-ignore a11y_no_static_element_interactions -->
                <!-- svelte-ignore a11y_missing_attribute -->
                <a
                  class="flex justify-between"
                  onclick={async () => {
                    change_member_role(
                      profile.userId,
                      role as RoomRole,
                      () => {
                        popover_list[i].hidePopover();
                      },
                      () => {
                        popover_list[i].hidePopover();
                        user_handle_results = [];
                        handle_name = "";
                      },
                    );
                  }}
                >
                  <div>{format_room_role_to_string(role as RoomRole)}</div>
                  {#if role === profile.role}
                    <Check></Check>
                  {/if}
                </a>
              </li>
            {/each}
            <hr class="my-2 h-px border-0 bg-gray-200" />

            <!-- svelte-ignore a11y_click_events_have_key_events -->
            <li>
              <!-- svelte-ignore a11y_click_events_have_key_events -->
              <!-- svelte-ignore a11y_no_static_element_interactions -->
              <!-- svelte-ignore a11y_missing_attribute -->
              <a
                class="flex justify-between"
                onclick={async () => {
                  remove_member(
                    profile.userId,
                    () => {
                      popover_list[i].hidePopover();
                    },
                    () => {
                      popover_list[i].hidePopover();
                      user_handle_results = [];
                      handle_name = "";
                    },
                  );
                }}
              >
                <div>Remove</div>
              </a>
            </li>
          </ul>
          <div class="join">
            <button
              class="btn btn-secondary join-item {profile.role === 'owner'
                ? 'rounded-full'
                : 'rounded-l-full'}"
            >
              {format_room_role_to_string(profile.role)}</button
            >

            {#if profile.role !== "owner"}
              <button
                class="btn btn-secondary join-item rounded-r-full"
                popovertarget="popover-{profile.handle}"
                style="anchor-name:--anchor-{profile.handle}"
              >
                <ChevronDown size={12}></ChevronDown>
              </button>
            {/if}
          </div>
        </div>
      </li>
    {/each}
  </ul>
  <h1 class=" font-bold">General Access Settings (Beta):</h1>
  <ul class="list bg-base-100 rounded-box shadow-md overflow-auto max-h-28">
    <li class="list-row">
      <ul
        class="dropdown menu w-52 rounded-box bg-base-100 shadow-sm"
        popover
        id="p-visibility"
        style="position-anchor:--a-visibility"
        bind:this={visibility_popover}
      >
        {#each ["publicView", "publicEdit", "restricted"] as visibility}
          <li>
            <!-- svelte-ignore a11y_click_events_have_key_events -->
            <!-- svelte-ignore a11y_no_static_element_interactions -->
            <!-- svelte-ignore a11y_missing_attribute -->
            <a
              class="flex justify-between"
              onclick={async () => {
                change_visibility(
                  visibility as RoomVisibility,
                  () => {
                    visibility_popover.hidePopover();
                  },
                  () => {
                    visibility_popover.hidePopover();
                  },
                );
              }}
            >
              <div>
                {format_room_visibility_to_string(visibility as RoomVisibility)}
              </div>
              {#if visibility === room_visibility}
                <Check></Check>
              {/if}
            </a>
          </li>
        {/each}
      </ul>
      <div></div>
      <div>
        <div>
          {format_room_visibility_to_string(room_visibility)}
        </div>
        <div class="text-xs font-semibold opacity-60">
          {get_room_visibility_description(room_visibility)}
        </div>
      </div>

      <div>
        <button
          class="btn rounded-full btn-secondary"
          popovertarget="p-visibility"
          style="anchor-name:--a-visibility"
        >
          <Pencil></Pencil>
        </button>
      </div>
    </li>
  </ul>
  <button
    class="btn w-full btn-primary"
    onclick={async () => {
      copy_text = "Link Copied!";
      await navigator.clipboard.writeText(window.location.href);
    }}>{copy_text}</button
  >
</GenericDialog>
