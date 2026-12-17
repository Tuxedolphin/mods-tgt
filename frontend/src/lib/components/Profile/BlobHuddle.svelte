<script lang="ts">
  import type { Profile } from "#lib/types/db_raw_types.js";
  import PersonBlob from "./PersonBlob.svelte";

  interface BlobHuddleProps {
    profiles: Profile[];
    /** Width of each blob in rem; they squeeze closer together when the space is narrower. */
    size: number;
    asleep?: boolean;
  }
  const { profiles, size, asleep = false }: BlobHuddleProps = $props();
</script>

<!-- Every slot but the last can shrink, and its blob spills over the next one -->
<span class="flex max-w-full min-w-0" aria-hidden="true">
  {#each profiles as profile, i (profile.userId)}
    <span
      class={i < profiles.length - 1 ? "min-w-0" : "shrink-0"}
      style:width="{i < profiles.length - 1 ? size * 0.7 : size}rem"
    >
      <PersonBlob
        {profile}
        {asleep}
        class="max-w-none"
        style="width: {size}rem; height: {size}rem"
      />
    </span>
  {/each}
</span>
