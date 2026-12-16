<script lang="ts">
  import { Edit, Pencil } from "@lucide/svelte";
  import { onMount } from "svelte";
  import Cropper from "svelte-easy-crop";
  import { goto } from "$app/navigation";
  import { resolve } from "$app/paths";
  import UserAvatarComponent from "$lib/components/Profile/UserAvatarComponent.svelte";
  import {
    clearUserData,
    currentUserInformation,
  } from "$lib/shared/shared.svelte";
  import { logout_db } from "$lib/utils/db_operations";
  import GenericDialog from "./GenericDialog.svelte";
  import ProfilePictureChangeComponent from "./ProfilePictureChangeComponent.svelte";

  // svelte-ignore non_reactive_update
  let dialog: HTMLDialogElement;

  let { size = 40 } = $props();

  // svelte-ignore non_reactive_update
  let change_image_dialog: HTMLDialogElement;
</script>

<button
  class="cursor-pointer rounded-full"
  aria-label="Account menu"
  onclick={() => dialog.showModal()}
>
  <UserAvatarComponent {size}></UserAvatarComponent>
</button>

<GenericDialog
  bind:dialog
>
  <div class="flex flex-col items-center align-middle w-full">
    <div class="relative">
      <UserAvatarComponent size={128}></UserAvatarComponent>
      <button
        class="absolute bottom-0 right-1 w-10 h-10 bg-primary rounded-full flex items-center justify-center cursor-pointer"
        aria-label="Change profile picture"
        onclick={() => change_image_dialog.showModal()}
      >
        <Pencil class="w-4 h-4" />
      </button>
    </div>

    <h3 class="text-2xl font-bold">
      Hi, {$currentUserInformation.username}
    </h3>
    <h3 class="italic">
      @{$currentUserInformation.handle}
    </h3>
    <div class="flex gap-1 w-full pt-2">
      <button
        class="btn btn-accent w-1/2"
        onclick={async () => {
          goto(resolve("/(app)/me"));
          dialog.close();
        }}>Manage Account</button
      >
      <button
        class="btn btn-error w-1/2"
        onclick={async () => {
          await logout_db();
          clearUserData();
          await goto(
            `${resolve("/login")}#info_message=${encodeURIComponent("You have been logged out.")}`,
          );
        }}>Logout</button
      >
    </div>
  </div>
</GenericDialog>

<GenericDialog
  bind:dialog={change_image_dialog}
>
  <ProfilePictureChangeComponent parentDialog={change_image_dialog}
  ></ProfilePictureChangeComponent>
</GenericDialog>
