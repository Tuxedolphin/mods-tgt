<script lang="ts">
  import { currentUserInformation } from "$lib/shared/shared.svelte";
  import type { Profile } from "$lib/types/db_raw_types";

  interface UserAvatarProps {
    size?: number;
    /** Defaults to the signed-in user. */
    user_info?: Pick<Profile, "username" | "avatarUrl">;
    /** Shown instead of a picture, e.g. "+3". */
    raw_text?: string;
  }
  let {
    size = 32,
    user_info = $currentUserInformation,
    raw_text = "",
  }: UserAvatarProps = $props();
</script>

<div class="avatar avatar-placeholder">
  <div
    class="@container rounded-full bg-neutral text-neutral-content"
    style="width: {size}px;"
  >
    {#if raw_text}
      <span class="text-[60cqi]">{raw_text}</span>
    {:else if user_info.avatarUrl}
      <img alt="" src={user_info.avatarUrl} />
    {:else}
      <span class="text-[60cqi]" aria-hidden="true"
        >{user_info.username?.charAt(0)}</span
      >
    {/if}
  </div>
</div>
