<script lang="ts" generics="T extends string | number">
  interface SegmentedControlProps {
    /** Names the group for screen readers. */
    label: string;
    /** `marked` puts a dot beside an option, e.g. a day with lessons. */
    options: readonly { value: T; label: string; marked?: boolean }[];
    /** What the dot says, for screen readers. */
    markedMeans?: string;
    value: T;
    onchange: (value: T) => void;
    class?: string;
  }
  const {
    label,
    options,
    markedMeans,
    value,
    onchange,
    class: className = "",
  }: SegmentedControlProps = $props();
</script>

<!-- One choice out of a few: an outlined tray with the chosen option filled in -->
<div
  role="group"
  aria-label={label}
  class="flex h-8 overflow-hidden rounded-field border-[1.5px] border-base-content/80 font-display text-sm font-medium {className}"
>
  {#each options as option (option.value)}
    <button
      type="button"
      class="flex flex-1 cursor-pointer items-center justify-center gap-1.5 px-3 not-first:border-l-[1.5px] not-first:border-base-content/80 focus-visible:outline-2 focus-visible:-outline-offset-4 focus-visible:outline-current {option.value ===
      value
        ? 'bg-chosen text-chosen-content'
        : 'bg-base-100 hover:bg-base-200'}"
      aria-pressed={option.value === value}
      onclick={() => onchange(option.value)}
    >
      {option.label}
      {#if option.marked && markedMeans}
        <span class="sr-only">{markedMeans}</span>
      {/if}
      {#if option.marked && option.value !== value}
        <span
          class="size-1.5 rounded-full bg-current opacity-60"
          aria-hidden="true"
        ></span>
      {/if}
    </button>
  {/each}
</div>
