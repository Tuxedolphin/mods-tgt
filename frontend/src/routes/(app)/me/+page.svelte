<script lang="ts">
  import { notify } from "$lib/stores/toasts";
  import { Check, Pencil } from "@lucide/svelte";
  import { debounce } from "es-toolkit/function";
  import { onMount } from "svelte";
  import { get } from "svelte/store";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import UserAvatarComponent from "$lib/components/Profile/UserAvatarComponent.svelte";
  import {
    clearUserData,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import type { Profile } from "$lib/types/db_raw_types";
  import {
    check_handle,
    delete_user,
    get_user_info,
    update_user_password,
    update_user_preferences,
    update_user_profile,
  } from "$lib/utils/db_operations";
  import GenericDialog from "../GenericDialog.svelte";
  import ProfilePictureChangeComponent from "../ProfilePictureChangeComponent.svelte";
  import type { PageProps } from "./$types";
  import { query_available_handle } from "$lib/utils/frontend_utils";
  import { colours } from "$lib/utils/formatting_utils";

  let current_user_info = $state({} as Profile);

  let loading = $state(false);
  let confirm_delete = $state("");
  // svelte-ignore non_reactive_update
  let change_image_dialog: HTMLDialogElement;

  let delete_error = $state("");

  onMount(async () => {
    const user_info = await get_user_info();

    if (user_info.isOk()) {
      current_user_info = user_info.value;
    } else {
      notify.error(user_info.error);
    }
  });

  // Handle:
  let handle_error = $state("");
  let handle_success = $state("");
  let check_handle_state = $state("");

  let password_error = $state("");
  let password_success = $state("");
  let old_password = $state("");
  let new_password = $state("");
  async function update_password() {
    password_error = password_success = "";
    loading = true;
    const result = await update_user_password(
      old_password,
      new_password,
    );

    if (result.isOk()) {
      password_success = "Password updated!";
      old_password = new_password = "";
    } else {
      password_error = result.error;
    }
    loading = false;
  }

  async function update_account() {
    handle_error = "";
    loading = true;
    const change = await update_user_profile(current_user_info);
    if (change.isErr()) {
      handle_error = change.error;
      loading = false;
      return;
    }

    const change_preferences = await update_user_preferences(current_user_info);
    // Refetch either way so the header shows whatever was actually saved
    await get_user_info();
    loading = false;

    if (change_preferences.isErr()) {
      notify.error(
        `Your profile was saved, but your colour and theme weren't: ${change_preferences.error}`,
      );
      return;
    }
    notify.success("Profile saved.");
  }

  const handleConfirmed = $derived(
    !!$currentUserInformation.handle &&
      confirm_delete.trim() === $currentUserInformation.handle,
  );

  async function delete_account() {
    if (!handleConfirmed) return;
    handle_error = "";
    loading = true;
    const result = await delete_user();

    if (result.isOk()) {
      const username = get(currentUserInformation).username;
      clearUserData();
      goto(resolve(`/forget-me-not?user=${username}`));
    } else {
      delete_error = result.error;
    }
    loading = false;
  }
</script>

<p class="mt-2 text-xl font-semibold">Customise your profile!</p>
<hr class="my-2 h-px border-0 bg-gray-200" />

<fieldset class="fieldset flex">
  <div class="relative">
    <UserAvatarComponent size={128}></UserAvatarComponent>
    <!-- svelte-ignore a11y_click_events_have_key_events -->
    <!-- svelte-ignore a11y_no_static_element_interactions -->
    <div
      class="absolute bottom-0 right-1 w-10 h-10 bg-primary rounded-full flex items-center justify-center"
      onclick={() => {
        change_image_dialog.show();
      }}
    >
      <Pencil class="w-4 h-4"></Pencil>
    </div>
  </div>
</fieldset>

<fieldset class="fieldset">
  <legend class="fieldset-legend">Your name:</legend>
  <input type="text" class="input" bind:value={current_user_info.username} />
</fieldset>

<fieldset class="fieldset">
  <legend class="fieldset-legend">Your Handle</legend>

  <input
    type="text"
    class="input"
    bind:value={current_user_info.handle}
    oninput={async (new_text) => {
      check_handle_state = handle_success = handle_error = "";
      check_handle_state = "Checking Handle availability...";
      query_available_handle(
        current_user_info.handle!,
        (fail) => {
          check_handle_state = handle_success = handle_error = "";
          handle_error = fail;
        },
        (success) => {
          check_handle_state = handle_success = handle_error = "";
          handle_success = success;
        },
      );
    }}
  />
  {#if handle_error}
    <p class="text-error">{handle_error}</p>
  {/if}

  {#if check_handle_state}
    <p class="italic">{check_handle_state}</p>
  {/if}

  {#if handle_success}
    <p class="text-success">{handle_success}</p>
  {/if}
</fieldset>

<fieldset class="fieldset">
  <legend class="fieldset-legend">What's your favorite colour?</legend>
  <div class="grid grid-cols-8 gap-1 max-w-xs">
    {#each colours as colour (colour)}
      <!-- svelte-ignore a11y_consider_explicit_label -->
      <button
        onclick={() => {
          current_user_info.colour = colour;
        }}
        class="flex items-center justify-around {colour} w-8 h-8 rounded-4xl text-black"
      >
        {#if current_user_info.colour === colour}
          <Check></Check>
        {/if}
      </button>
    {/each}
  </div>
</fieldset>
<fieldset class="fieldset">
  <button
    onclick={async () => {
      await update_account();
    }}
    class="btn btn-primary max-w-xs"
      disabled={loading}
    >Save Changes</button
  >
</fieldset>

<p class="mt-2 text-xl font-semibold">Account Security</p>
<hr class="my-2 h-px border-0 bg-gray-200" />

<fieldset class="fieldset">
  <legend class="fieldset-legend">Current password</legend>
  <input type="password" class="input" bind:value={old_password} />

  <legend class="fieldset-legend">New password</legend>
  <input type="password" class="input" bind:value={new_password} />

  {#if password_error}
    <p class="text-error">{password_error}</p>
  {/if}

  {#if password_success}
    <p class="text-success">{password_success}</p>
  {/if}
  <button
    onclick={async () => {
      await update_password();
    }}
    class="btn btn-primary max-w-xs"
      disabled={loading}
    >Change Password</button
  >
</fieldset>

<p class="mt-2 text-xl font-semibold text-error">DANGER ZONE!</p>
<hr class="my-2 h-px border-0 bg-gray-200" />

<fieldset class="fieldset">
  <legend class="fieldset-legend">Confirm your handle:</legend>
  <input
    type="text"
    class="input"
    placeholder="Type your handle"
    bind:value={confirm_delete}
  />
  <p class="text-error">{delete_error}</p>
  <p class="label text-wrap">
    We're sorry to see you go. To delete your account, type your handle ({$currentUserInformation.handle})
    and press the delete button
  </p>
</fieldset>
<fieldset class="fieldset">
  <button
    onclick={async () => {
      await delete_account();
    }}
    class="btn btn-error max-w-xs"
    disabled={loading || !handleConfirmed}>Delete my account</button
  >
</fieldset>

<GenericDialog
  bind:dialog={change_image_dialog}
  closeHandler={() => {
    /*Intentially Left Empty*/
  }}
>
  <ProfilePictureChangeComponent parentDialog={change_image_dialog}
  ></ProfilePictureChangeComponent>
</GenericDialog>
