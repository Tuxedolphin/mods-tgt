<script lang="ts">
  import PageHeading from "$lib/components/PageHeading.svelte";
  import { notify } from "$lib/stores/toasts";
  import { Check, Pencil } from "@lucide/svelte";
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
    delete_user,
    get_user_info,
    update_user_password,
    update_user_preferences,
    update_user_profile,
  } from "$lib/utils/db_operations";
  import GenericDialog from "$lib/components/GenericDialog.svelte";
  import ProfilePictureChangeComponent from "../ProfilePictureChangeComponent.svelte";
  import HandleField from "$lib/components/Profile/HandleField.svelte";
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
  let save_error = $state("");
  let handle_invalid = $state(false);

  let password_error = $state("");
  let password_success = $state("");
  let old_password = $state("");
  let new_password = $state("");
  async function update_password() {
    password_error = password_success = "";
    loading = true;
    const result = await update_user_password(old_password, new_password);

    if (result.isOk()) {
      password_success = "Password updated!";
      old_password = new_password = "";
    } else {
      password_error = result.error;
    }
    loading = false;
  }

  async function update_account() {
    save_error = "";
    loading = true;
    const change = await update_user_profile(current_user_info);
    if (change.isErr()) {
      save_error = change.error;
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
    delete_error = "";
    loading = true;
    const result = await delete_user();

    if (result.isOk()) {
      const username = get(currentUserInformation).username;
      clearUserData();
      goto(
        `${resolve("/forget-me-not")}?user=${encodeURIComponent(username ?? "")}`,
      );
    } else {
      delete_error = result.error;
    }
    loading = false;
  }
</script>

<PageHeading title="Profile" />
<hr class="my-2 h-px border-0 bg-gray-200" />

<fieldset class="fieldset flex">
  <div class="relative">
    <UserAvatarComponent size={128}></UserAvatarComponent>
    <button
      class="absolute right-1 bottom-0 flex h-10 w-10 cursor-pointer items-center justify-center rounded-full bg-primary"
      aria-label="Change profile picture"
      onclick={() => change_image_dialog.showModal()}
    >
      <Pencil class="h-4 w-4" />
    </button>
  </div>
</fieldset>

<fieldset class="fieldset">
  <legend class="fieldset-legend">Your name</legend>
  <input
    type="text"
    class="input"
    aria-label="Your name"
    autocomplete="name"
    bind:value={current_user_info.username}
  />
</fieldset>

<HandleField
  bind:value={current_user_info.handle!}
  bind:invalid={handle_invalid}
/>
{#if save_error}
  <p class="text-sm text-error-text">{save_error}</p>
{/if}

<fieldset class="fieldset">
  <legend class="fieldset-legend">Favourite colour</legend>
  <div class="grid max-w-xs grid-cols-8 gap-1">
    {#each colours as colour (colour)}
      <button
        aria-label={colour.slice(3, colour.lastIndexOf("-"))}
        aria-pressed={current_user_info.colour === colour}
        onclick={() => {
          current_user_info.colour = colour;
        }}
        class="flex items-center justify-around {colour} h-8 w-8 rounded-4xl text-black"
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
    class="btn max-w-xs btn-primary"
    disabled={loading || handle_invalid}>Save changes</button
  >
</fieldset>

<h2 class="mt-10 text-xl font-semibold">Account security</h2>
<hr class="my-2 h-px border-0 bg-gray-200" />

<fieldset class="fieldset">
  <legend class="fieldset-legend">Change password</legend>
  <label class="label" for="current-password">Current password</label>
  <input
    id="current-password"
    type="password"
    class="input"
    autocomplete="current-password"
    bind:value={old_password}
  />

  <label class="label" for="new-password">New password</label>
  <input
    id="new-password"
    type="password"
    class="input"
    autocomplete="new-password"
    minlength="6"
    bind:value={new_password}
  />

  {#if password_error}
    <p class="text-error-text">{password_error}</p>
  {/if}

  {#if password_success}
    <p class="text-success-text">{password_success}</p>
  {/if}
  <button
    onclick={async () => {
      await update_password();
    }}
    class="btn max-w-xs btn-primary"
    disabled={loading}>Change password</button
  >
</fieldset>

<h2 class="mt-10 border-l-4 border-error pl-2 text-xl font-semibold">
  Danger zone
</h2>
<hr class="my-2 h-px border-0 bg-gray-200" />

<fieldset class="fieldset">
  <legend class="fieldset-legend">Confirm your handle</legend>
  <input
    aria-label="Type your handle to confirm"
    type="text"
    class="input"
    placeholder="Type your handle"
    bind:value={confirm_delete}
  />
  <p class="text-error-text">{delete_error}</p>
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
    class="btn max-w-xs btn-error"
    disabled={loading || !handleConfirmed}>Delete my account</button
  >
</fieldset>

<GenericDialog bind:dialog={change_image_dialog} label="Change profile picture">
  <ProfilePictureChangeComponent parentDialog={change_image_dialog}
  ></ProfilePictureChangeComponent>
</GenericDialog>
