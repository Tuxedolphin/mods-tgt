<script lang="ts">
  import { Check } from "@lucide/svelte";
  import { colours } from "#lib/utils/formatting_utils.js";

  let { value = $bindable() }: { value: string | null } = $props();
</script>

<fieldset class="fieldset">
  <legend class="fieldset-legend">Favourite colour</legend>
  <div class="grid max-w-xs grid-cols-8 gap-1">
    {#each colours as colour (colour)}
      <button
        type="button"
        aria-label={colour.slice(3, colour.lastIndexOf("-"))}
        aria-pressed={value === colour}
        onclick={() => (value = colour)}
        class="flex items-center justify-around {colour} h-8 w-8 rounded-4xl text-black"
      >
        {#if value === colour}<Check aria-hidden="true" />{/if}
      </button>
    {/each}
  </div>
</fieldset>
