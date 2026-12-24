<script lang="ts">
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import PersonBlob from "./PersonBlob.svelte";
  import type { Profile } from "#lib/types/db_raw_types.js";

  interface UserAvatarProps {
    size?: number;
    /** Defaults to the signed-in user. */
    user_info?: Pick<
      Profile,
      "userId" | "username" | "handle" | "colour" | "avatarUrl"
    >;
    /** Shown instead of a picture, e.g. "+3". */
    raw_text?: string;
  }
  let {
    size = 32,
    user_info = $currentUserInformation,
    raw_text = "",
  }: UserAvatarProps = $props();
</script>

{#if !raw_text && !user_info.avatarUrl}
  <PersonBlob
    profile={user_info}
    detailed={size >= 40}
    style="width: {size}px; height: {size}px"
  />
{:else}
  <div class="avatar avatar-placeholder">
    <div
      class="@container rounded-full bg-neutral text-neutral-content"
      style="width: {size}px;"
    >
      {#if raw_text}
        <span class="text-[60cqi]">{raw_text}</span>
      {:else}
        <img alt="" src={user_info.avatarUrl} />
      {/if}
    </div>
  </div>
{/if}
