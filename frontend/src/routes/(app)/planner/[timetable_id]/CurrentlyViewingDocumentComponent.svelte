<script lang="ts">
  import { displayName } from "#lib/utils/formatting_utils.js";
  import UserAvatarComponent from "#lib/components/Profile/UserAvatarComponent.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import type { RoomProfile } from "#lib/types/db_raw_types.js";

  interface CurrentlyViewingDocumentComponentProps {
    profiles: RoomProfile[];
  }

  let { profiles }: CurrentlyViewingDocumentComponentProps = $props();

  let currently_online = $derived(
    profiles.filter(
      (x) => x.isInRoom && x.userId !== $currentUserInformation.userId,
    ),
  );

  const MAX_SHOWN = 2;
</script>

{#if currently_online.length > 0}
  <div class="flex -space-x-2" role="group" aria-label="Also here now">
    {#each currently_online.slice(0, MAX_SHOWN) as profile (profile.userId)}
      <span title={displayName(profile, undefined, "")}>
        <UserAvatarComponent user_info={profile} />
      </span>
    {/each}
    {#if currently_online.length > MAX_SHOWN}
      <UserAvatarComponent raw_text="+{currently_online.length - MAX_SHOWN}" />
    {/if}
  </div>
{/if}
