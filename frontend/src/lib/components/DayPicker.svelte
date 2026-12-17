<script lang="ts">
  import type { WeekDay } from "#lib/types/db_raw_types.js";

  interface DayPickerProps {
    /** Names the group for screen readers. */
    label: string;
    value: WeekDay[];
  }
  let { label, value = $bindable() }: DayPickerProps = $props();

  const DAYS: WeekDay[] = [
    "monday",
    "tuesday",
    "wednesday",
    "thursday",
    "friday",
    "saturday",
  ];
</script>

<div role="group" aria-label={label} class="grid grid-cols-6 gap-1">
  {#each DAYS as day (day)}
    {@const chosen = value.includes(day)}
    <button
      type="button"
      class="btn px-0 btn-sm {chosen ? 'bg-chosen! text-chosen-content!' : ''}"
      aria-pressed={chosen}
      aria-label={day.charAt(0).toUpperCase() + day.slice(1)}
      onclick={() =>
        (value = chosen ? value.filter((d) => d !== day) : [...value, day])}
    >
      <span class="capitalize">{day.slice(0, 3)}</span>
    </button>
  {/each}
</div>
