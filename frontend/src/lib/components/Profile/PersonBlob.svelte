<script lang="ts">
  import type { SVGAttributes } from "svelte/elements";
  import type { Profile } from "#lib/types/db_raw_types.js";
  import { cssColour, initialOf, seedOf } from "#lib/utils/formatting_utils.js";

  interface PersonBlobProps extends SVGAttributes<SVGSVGElement> {
    profile: Pick<Profile, "userId" | "username" | "handle" | "colour">;
    /** Dozing and colourless, for someone hidden from the grid. */
    asleep?: boolean;
    /** Adds the shine and blush marks the drawn characters have, which need some size to read. */
    detailed?: boolean;
    /** Left off where something covers the lower half. */
    initial?: boolean;
  }
  let {
    profile,
    asleep = false,
    detailed = false,
    initial = true,
    class: className = "",
    ...rest
  }: PersonBlobProps = $props();

  // Cousins of the three in the logo: a pear, a dumpling and one that leans
  const BODIES = [
    "M16 2C10.5 2 8.6 6 7.6 10C6.6 14.5 2.5 17 2.5 23C2.5 28.5 8 30.5 16 30.5S29.5 28.5 29.5 23C29.5 17 25.4 14.5 24.4 10C23.4 6 21.5 2 16 2Z",
    "M16 2.5C9 2.5 5 8 3.6 15C2 24 5 30.5 16 30.5S30 24 28.4 15C27 8 23 2.5 16 2.5Z",
    "M14 2C8.6 2 7 6.5 6.6 11C6.2 15.5 2 18 2.2 23.5C2.4 28.8 8 30.5 16 30.5S30 28 29.6 22.5C29.2 17 25 15.5 23.2 10C21.6 5 19 2 14 2Z",
  ];
  // Each follows its own body's shoulder
  const SHINES = [
    "M18.4 4.4Q20.6 5 21.6 7.2",
    "M20 5Q23.4 6.4 25.1 9.4",
    "M16.6 4.4Q19.4 5 20.6 7.6",
  ];
  const MOUTHS = [
    "M13 13.2Q16 16 19 13.2",
    "M12.6 13Q14.3 15.4 16 13Q17.7 15.4 19.4 13",
    "M13.4 13H18.6Q18 16.4 16 16.4T13.4 13Z",
    "M13.4 13.4Q16.6 15.6 18.8 12.6",
  ];

  // Drawn from the account, so a person looks the same to everyone and everywhere
  const seed = $derived(seedOf(profile.userId));
  const body = $derived(BODIES[seed % BODIES.length]);
  const mouth = $derived(
    MOUTHS[Math.floor(seed / BODIES.length) % MOUTHS.length],
  );
</script>

<svg
  viewBox="0 0 32 32"
  class="shrink-0 {asleep ? 'text-base-content' : 'text-ink'} {className}"
  fill="none"
  stroke="currentColor"
  stroke-width="1.8"
  stroke-linecap="round"
  stroke-linejoin="round"
  aria-hidden="true"
  {...rest}
>
  <path d={body} fill={asleep ? "none" : cssColour(profile.colour)} />
  {#if asleep}
    <path d="M11 10.5Q12.3 12 13.6 10.5M18.4 10.5Q19.7 12 21 10.5" />
  {:else}
    <g stroke="none" fill="currentColor">
      <circle cx="12.4" cy="9.8" r="1.4" />
      <circle cx="19.6" cy="9.8" r="1.4" />
    </g>
    <g stroke="none" class="fill-rose-300">
      <circle cx="9.9" cy="12.8" r="1.9" />
      <circle cx="22.1" cy="12.8" r="1.9" />
    </g>
    {#if detailed}
      <path d={SHINES[seed % SHINES.length]} class="stroke-shine" />
      <path
        d="M9.2 13.6L9.8 12.2M10.5 13.6L11.1 12.2M21 13.6L21.6 12.2M22.3 13.6L22.9 12.2"
        class="stroke-blush"
        stroke-width="0.7"
      />
    {/if}
    <path d={mouth} stroke-width="1.5" />
  {/if}
  {#if initial}
    <text
      x="16"
      y="27.4"
      text-anchor="middle"
      font-size="11.5"
      font-weight="700"
      stroke="none"
      fill="currentColor"
      class="font-display">{initialOf(profile)}</text
    >
  {/if}
</svg>
