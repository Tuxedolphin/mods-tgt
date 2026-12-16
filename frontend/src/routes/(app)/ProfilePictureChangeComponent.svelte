<script lang="ts">
  import { notify } from "$lib/stores/toasts";
  import Cropper, { type CropArea } from "svelte-easy-crop";
  import {
    delete_user_profile_photo,
    get_user_info,
    update_user_profile_photo,
  } from "$lib/utils/db_operations";

  interface ProfilePictureChangeComponentProps {
    parentDialog: HTMLDialogElement;
  }

  let loading = $state(false);
  let error = $state("");

  let { parentDialog }: ProfilePictureChangeComponentProps = $props();

  let image_files: FileList | undefined = $state();

  let image = $state();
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
  <p class="mb-1 text-lg font-bold">Change your photo</p>

  <p class="text-error-text">{error}</p>
  <div>
    <input
      type="file"
      accept="image/png, image/jpeg, image/webp, .png, .jpg, .jpeg, .webp"
      class="file-input w-full"
      bind:files={image_files}
      onchange={() => {
        if (image) URL.revokeObjectURL(image as string);
        image = image_files?.[0] ? URL.createObjectURL(image_files[0]) : "";
      }}
    />
    {#if image}
      <div class="relative my-1 h-80 w-full">
        <Cropper
          image={image as string}
          oncropcomplete={(e) => {
            crop_area = e.pixels;
          }}
          bind:crop
          bind:zoom
          aspect={1}
        ></Cropper>
      </div>

      <button
        class="btn my-1 w-full btn-accent"
        disabled={loading}
        onclick={async () => {
          error = "";
          loading = true;
          const cropped_image = await getCroppedImg(image as string, crop_area);
          if (!cropped_image) {
            error = "Couldn't read that image. Please try another one.";
            loading = false;
            return;
          }
          const result = await update_user_profile_photo(cropped_image);

          if (result.isOk()) {
            URL.revokeObjectURL(image as string);
            image = "";
            crop_area = {
              height: 0,
              width: 0,
              x: 0,
              y: 0,
            };
            image_files = undefined;
          } else {
            error = result.error;
            loading = false;
            return;
          }

          // get_user_info also updates the cached profile used by the header
          await get_user_info();
          loading = false;
          parentDialog.close();
          notify.success("Profile picture updated.");
        }}>Upload image</button
      >
    {/if}
  </div>

  <div class="divider"></div>

  <button
    class="btn btn-error"
    disabled={loading}
    onclick={async () => {
      loading = true;
      error = "";
      const delete_request = await delete_user_profile_photo();

      if (delete_request.isErr()) {
        loading = false;
        error = delete_request.error;
        return;
      }

      await get_user_info();
      loading = false;
      parentDialog.close();
      notify.success("Profile picture removed.");
    }}>Remove profile picture</button
  >
</div>
