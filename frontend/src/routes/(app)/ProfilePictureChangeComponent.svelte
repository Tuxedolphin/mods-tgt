<script lang="ts">
  import { notify } from "$lib/stores/toasts";
  import Cropper, { type CropArea } from "svelte-easy-crop";
  import {
    delete_user_profile_photo,
    get_user_info,
    update_user_profile_photo,
  } from "$lib/utils/db_operations";

  import { currentUserInformation } from "$lib/shared/shared.svelte";

  interface ProfilePictureChangeComponentProps {
    /** Called after the picture is changed or removed, e.g. to close the dialog. */
    ondone?: () => void;
  }

  let loading = $state(false);
  let error = $state("");

  let { ondone }: ProfilePictureChangeComponentProps = $props();
  const id = $props.id();

  let image_files: FileList | undefined = $state();

  let image = $state("");
  let crop = $state({ x: 0, y: 0 });
  let zoom = $state(1);
  let crop_area: CropArea = $state({
    height: 0,
    width: 0,
    x: 0,
    y: 0,
  });
  // The server stores 256px avatars and rejects anything not exactly square, so send a
  // small square instead of the full photo
  const UPLOAD_SIZE = 512;

  async function getCroppedImg(imageSrc: string, pixelCrop: CropArea) {
    const image = await createImage(imageSrc);
    const side = Math.max(
      1,
      Math.round(Math.min(pixelCrop.width, pixelCrop.height)),
    );
    const size = Math.min(side, UPLOAD_SIZE);

    const canvas = document.createElement("canvas");
    canvas.width = canvas.height = size;
    const ctx = canvas.getContext("2d");
    if (!ctx) return null;

    ctx.imageSmoothingQuality = "high";
    ctx.drawImage(
      image,
      pixelCrop.x,
      pixelCrop.y,
      side,
      side,
      0,
      0,
      size,
      size,
    );

    return new Promise<Blob | null>((resolve) => {
      canvas.toBlob(resolve, "image/jpeg", 0.9);
    });
  }

  async function upload() {
    error = "";
    loading = true;
    const cropped_image = await getCroppedImg(image, crop_area);
    if (!cropped_image) {
      error = "Couldn't read that image. Please try another one.";
      loading = false;
      return;
    }
    const result = await update_user_profile_photo(cropped_image);
    if (result.isErr()) {
      error = result.error;
      loading = false;
      return;
    }

    URL.revokeObjectURL(image);
    image = "";
    image_files = undefined;
    // get_user_info also updates the cached profile used by the header
    await get_user_info();
    loading = false;
    ondone?.();
    notify.success("Profile picture updated.");
  }

  async function removePhoto() {
    loading = true;
    error = "";
    const result = await delete_user_profile_photo();
    if (result.isErr()) {
      loading = false;
      error = result.error;
      return;
    }

    await get_user_info();
    loading = false;
    ondone?.();
    notify.success("Profile picture removed.");
  }

  function createImage(url: string) {
    return new Promise<HTMLImageElement>((resolve, reject) => {
      const image = new Image();
      image.addEventListener("load", () => resolve(image));
      image.addEventListener("error", reject);
      image.setAttribute("crossOrigin", "anonymous");
      image.src = url;
    });
  }
</script>

<div class="flex flex-col">
  <h2 class="mb-2 text-lg font-bold">Change your photo</h2>

  <label for="{id}-file" class="mb-1 text-sm">Choose a photo</label>
  <input
    id="{id}-file"
    type="file"
    accept="image/png, image/jpeg, image/webp, .png, .jpg, .jpeg, .webp"
    class="file-input w-full"
    bind:files={image_files}
    onchange={() => {
      error = "";
      if (image) URL.revokeObjectURL(image);
      image = image_files?.[0] ? URL.createObjectURL(image_files[0]) : "";
    }}
  />
  {#if image}
    <p class="mt-2 text-sm text-base-content/80">
      Drag to position it, and pinch or scroll to zoom.
    </p>
    <div class="relative my-1 h-80 w-full">
      <Cropper
        {image}
        oncropcomplete={(e) => {
          crop_area = e.pixels;
        }}
        bind:crop
        bind:zoom
        aspect={1}
      ></Cropper>
    </div>

    <button
      class="btn my-1 w-full btn-primary"
      disabled={loading}
      onclick={upload}
    >
      {#if loading}<span class="loading loading-xs loading-spinner"></span>{/if}
      Save photo
    </button>
  {/if}

  <div role="alert">
    {#if error}<p class="mt-2 text-sm text-error-text">{error}</p>{/if}
  </div>

  {#if $currentUserInformation.avatarUrl && !image}
    <div class="divider"></div>
    <button
      class="btn btn-ghost text-error-text"
      disabled={loading}
      onclick={removePhoto}>Remove current photo</button
    >
  {/if}
</div>
