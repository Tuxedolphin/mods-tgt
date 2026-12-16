<script lang="ts">
  import type { Profile } from "$lib/types/db_raw_types";
  import {
    default_colour_fallback,
    initialOf,
  } from "$lib/utils/formatting_utils";

  interface PersonInitialProps {
    profile: Pick<Profile, "username" | "handle" | "colour">;
    /** Off shows an empty ring, for someone hidden from the grid. */
    filled?: boolean;
  }
  let { profile, filled = true }: PersonInitialProps = $props();
</script>

<!-- One badge for the people chips and the lessons, so the two always match -->
<span
  class="grid size-4 shrink-0 place-items-center rounded-full text-[9px] font-bold text-neutral-900 ring-1 ring-neutral-900/30 {filled
    ? (profile.colour ?? default_colour_fallback)
    : 'bg-transparent'}"
  aria-hidden="true">{initialOf(profile)}</span
>
