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

  let current_user_info: Profile | undefined = $state();

  // Each form has its own busy flag, so saving a name doesn't lock the password form
  let saving = $state(false);
  let changing_password = $state(false);
  let deleting = $state(false);
  let confirm_delete = $state("");
  let change_image_dialog: HTMLDialogElement | undefined = $state();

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
    if (changing_password) return;
    password_error = password_success = "";
    changing_password = true;
    const result = await update_user_password(old_password, new_password);

    if (result.isOk()) {
      password_success = "Password updated!";
      old_password = new_password = "";
    } else {
      password_error = result.error;
    }
    changing_password = false;
  }

  async function update_account() {
    if (!current_user_info || saving || handle_invalid) return;
    save_error = "";
    saving = true;
    const change = await update_user_profile(current_user_info);
    if (change.isErr()) {
      save_error = change.error;
      saving = false;
      return;
    }

    const change_preferences = await update_user_preferences(current_user_info);
    // Refetch either way so the header shows whatever was actually saved
    await get_user_info();
    saving = false;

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
    if (!handleConfirmed || deleting) return;
    delete_error = "";
    deleting = true;
    const result = await delete_user();

    if (result.isOk()) {
      const username = get(currentUserInformation).username;
      clearUserData();
      // Passed as navigation state, not in the URL, so nobody can link to a fake goodbye
      goto(resolve("/forget-me-not"), {
        state: { farewellName: username ?? "" },
      });
    } else {
      delete_error = result.error;
    }
    deleting = false;
  }

  const submit = (action: () => Promise<void>) => (e: SubmitEvent) => {
    e.preventDefault();
    void action();
  };
</script>

<svelte:head><title>Profile · Mods Together</title></svelte:head>

<PageHeading title="Profile" />
<hr class="my-2 border-base-300" />

<div class="relative w-fit">
  <UserAvatarComponent size={128}></UserAvatarComponent>
  <button
    type="button"
    class="btn absolute right-1 bottom-0 btn-circle btn-primary"
    aria-label="Change profile picture"
    title="Change profile picture"
    onclick={() => change_image_dialog?.showModal()}
  >
    <Pencil class="size-4" aria-hidden="true" />
  </button>
</div>

{#if current_user_info}
  <form class="flex flex-col" onsubmit={submit(update_account)}>
    <fieldset class="fieldset">
      <label class="fieldset-legend" for="me-name">Your name</label>
      <input
        id="me-name"
        type="text"
        class="input"
        autocomplete="name"
        required
        maxlength="50"
        bind:value={current_user_info.username}
      />
    </fieldset>

    <HandleField
      bind:value={current_user_info.handle!}
      bind:invalid={handle_invalid}
    />

    <fieldset class="fieldset">
      <legend class="fieldset-legend">Favourite colour</legend>
      <div class="grid max-w-xs grid-cols-8 gap-1">
        {#each colours as colour (colour)}
          <button
            type="button"
            aria-label={colour.slice(3, colour.lastIndexOf("-"))}
            aria-pressed={current_user_info.colour === colour}
            onclick={() => {
              current_user_info!.colour = colour;
            }}
            class="flex items-center justify-around {colour} h-8 w-8 rounded-4xl text-black"
          >
            {#if current_user_info.colour === colour}
              <Check aria-hidden="true"></Check>
            {/if}
          </button>
        {/each}
      </div>
    </fieldset>

    <div role="alert">
      {#if save_error}<p class="text-sm text-error-text">{save_error}</p>{/if}
    </div>
    <button
      type="submit"
      class="btn mt-2 max-w-xs btn-primary"
      disabled={saving || handle_invalid}
    >
      {#if saving}<span class="loading loading-xs loading-spinner"></span>{/if}
      Save changes
    </button>
  </form>
{:else}
  <div
    role="status"
    aria-label="Loading your profile"
    class="mt-4 flex flex-col gap-3"
  >
    {#each { length: 3 }, i (i)}
      <div class="h-4 w-24 skeleton"></div>
      <div class="h-10 w-xs max-w-full skeleton"></div>
    {/each}
  </div>
{/if}

<h2 class="mt-10 text-xl font-semibold">Account security</h2>
<hr class="my-2 border-base-300" />

<form class="flex flex-col" onsubmit={submit(update_password)}>
  <fieldset class="fieldset">
    <legend class="fieldset-legend">Change password</legend>
    <label class="label" for="current-password">Current password</label>
    <input
      id="current-password"
      type="password"
      class="input"
      autocomplete="current-password"
      required
      bind:value={old_password}
    />

    <label class="label" for="new-password">New password</label>
    <input
      id="new-password"
      type="password"
      class="input"
      autocomplete="new-password"
      required
      minlength="6"
      aria-describedby="new-password-help"
      bind:value={new_password}
    />
    <p id="new-password-help" class="text-xs text-base-content/80">
      At least 6 characters.
    </p>
  </fieldset>

  <div role="alert">
    {#if password_error}<p class="text-sm text-error-text">
        {password_error}
      </p>{/if}
  </div>
  <div role="status">
    {#if password_success}<p class="text-sm text-success-text">
        {password_success}
      </p>{/if}
  </div>
  <button
    type="submit"
    class="btn mt-2 max-w-xs btn-primary"
    disabled={changing_password}
  >
    {#if changing_password}<span class="loading loading-xs loading-spinner"
      ></span>{/if}
    Change password
  </button>
</form>

<h2 class="mt-10 border-l-4 border-error pl-2 text-xl font-semibold">
  Delete account
</h2>
<hr class="my-2 border-base-300" />

<form class="flex flex-col" onsubmit={submit(delete_account)}>
  <p class="max-w-prose text-sm">
    This deletes your profile and every timetable you own, including shared
    ones. It can't be undone.
  </p>
  <fieldset class="fieldset">
    <label class="fieldset-legend" for="confirm-delete"
      >Type your handle, {$currentUserInformation.handle}, to confirm</label
    >
    <input
      id="confirm-delete"
      type="text"
      class="input"
      autocomplete="off"
      autocapitalize="none"
      spellcheck="false"
      bind:value={confirm_delete}
    />
  </fieldset>
  <div role="alert">
    {#if delete_error}<p class="text-sm text-error-text">{delete_error}</p>{/if}
  </div>
  <button
    type="submit"
    class="btn mt-2 max-w-xs btn-error"
    disabled={deleting || !handleConfirmed}
  >
    {#if deleting}<span class="loading loading-xs loading-spinner"></span>{/if}
    Delete my account
  </button>
</form>

<GenericDialog bind:dialog={change_image_dialog} label="Change profile picture">
  <ProfilePictureChangeComponent ondone={() => change_image_dialog?.close()} />
</GenericDialog>
