<script lang="ts">
  import { X } from "@lucide/svelte";
  import DayPicker from "#lib/components/DayPicker.svelte";
  import GenericDialog from "#lib/components/GenericDialog.svelte";
  import {
    KEPT_KINDS,
    keptHours,
    stopKeeping,
  } from "#lib/timetable/kept_times.js";
  import { roomHub } from "#lib/stores/roomHub.js";
  import { getRoomView } from "#lib/timetable/room_context.js";
  import { clock } from "#lib/timetable/week.js";
  import type { KeptTimeKind, WeekDay } from "#lib/types/db_raw_types.js";

  let { dialog = $bindable() }: { dialog?: HTMLDialogElement } = $props();

  const room = getRoomView();
  const id = $props.id();
  const KINDS = Object.entries(KEPT_KINDS) as [
    KeptTimeKind,
    (typeof KEPT_KINDS)[KeptTimeKind],
  ][];
  const USUAL_HOURS: Record<KeptTimeKind, [number, number]> = {
    lunch: [720, 780],
    study: [840, 960],
    activity: [1080, 1200],
    dayOff: [0, 1440],
    other: [720, 780],
  };
  // Half hours from 08:00 to 22:00
  const TIMES = Array.from({ length: 29 }, (_, i) => 480 + i * 30);

  let kind: KeptTimeKind = $state("lunch");
  let name = $state("");
  let days: WeekDay[] = $state([]);
  let start = $state(720);
  let end = $state(780);
  let problem = $state("");
  let saving = $state(false);

  function choose(next: KeptTimeKind) {
    kind = next;
    [start, end] = USUAL_HOURS[next];
    problem = "";
  }

  async function add(event: SubmitEvent) {
    event.preventDefault();
    if (saving) return;
    problem =
      days.length === 0
        ? "Pick at least one day."
        : start >= end
          ? "The end has to be after the start."
          : "";
    if (problem) return;
    saving = true;
    const label =
      (kind === "other" && name.trim()) ||
      (kind === "other" ? "Kept free" : KEPT_KINDS[kind].label);
    try {
      // Reported here rather than in a toast, which would sit behind the dialog
      await roomHub.invoke(
        "AddKeptTimes",
        days.map((day) => ({ kind, label, day, start, end })),
      );
      days = [];
      name = "";
    } catch (e) {
      problem = (e as Error).message;
    } finally {
      saving = false;
    }
  }
</script>

<GenericDialog bind:dialog label="Keep time free">
  <h3 class="text-lg font-semibold">Keep time free</h3>
  <p class="mt-1 text-sm text-base-content/80">
    Everyone in this timetable sees these. Classes that run into one are marked,
    and finding a better fit works around them.
  </p>

  {#if room.keptTimes.length > 0}
    <ul
      class="mt-4 divide-y divide-base-300 rounded-box border border-base-300"
    >
      {#each room.keptTimes as kept (kept.id)}
        {@const Icon = KEPT_KINDS[kept.kind].icon}
        <li class="flex items-center gap-3 py-1 pr-1 pl-3 text-sm">
          <Icon size={16} aria-hidden="true" />
          <span class="min-w-0 flex-1 font-medium wrap-anywhere"
            >{kept.label}</span
          >
          <span class="shrink-0 text-base-content/80">
            <span class="capitalize">{kept.day.slice(0, 3)}</span>,
            {keptHours(kept)}
          </span>
          {#if room.canEdit}
            <button
              type="button"
              class="btn btn-square btn-ghost btn-sm"
              aria-label="Stop keeping {kept.label} on {kept.day} free"
              title="Remove"
              onclick={() => stopKeeping(kept)}><X size={16} /></button
            >
          {/if}
        </li>
      {/each}
    </ul>
  {/if}

  {#if room.canEdit}
    <form class="mt-4 flex flex-col gap-4" onsubmit={add}>
      <div role="group" aria-label="What for" class="flex flex-wrap gap-1.5">
        {#each KINDS as [value, { label, icon: Icon }] (value)}
          <button
            type="button"
            class="btn gap-1.5 btn-sm {kind === value
              ? 'bg-chosen! text-chosen-content!'
              : ''}"
            aria-pressed={kind === value}
            onclick={() => choose(value)}
          >
            <Icon size={14} aria-hidden="true" />
            {label}
          </button>
        {/each}
      </div>

      {#if kind === "other"}
        <div>
          <label class="mb-1 block text-sm font-medium" for="{id}-name"
            >What is it?</label
          >
          <input
            id="{id}-name"
            class="input w-full"
            maxlength="40"
            placeholder="Choir practice"
            bind:value={name}
          />
        </div>
      {/if}

      <div>
        <p class="mb-1 text-sm font-medium">Days</p>
        <DayPicker label="Days" bind:value={days} />
      </div>

      {#if kind !== "dayOff"}
        <div class="grid grid-cols-2 gap-3">
          <div>
            <label class="mb-1 block text-sm font-medium" for="{id}-start"
              >From</label
            >
            <select id="{id}-start" class="select w-full" bind:value={start}>
              {#each TIMES.slice(0, -1) as time (time)}
                <option value={time}>{clock(time)}</option>
              {/each}
            </select>
          </div>
          <div>
            <label class="mb-1 block text-sm font-medium" for="{id}-end"
              >Until</label
            >
            <select id="{id}-end" class="select w-full" bind:value={end}>
              {#each TIMES.slice(1) as time (time)}
                <option value={time}>{clock(time)}</option>
              {/each}
            </select>
          </div>
        </div>
      {/if}

      <div role="alert">
        {#if problem}<p class="text-sm text-error-text">{problem}</p>{/if}
      </div>
      <button class="btn self-end btn-primary" disabled={saving}>
        {#if saving}<span class="loading loading-sm loading-spinner"
          ></span>{/if}
        Keep free
      </button>
    </form>
  {/if}
</GenericDialog>
