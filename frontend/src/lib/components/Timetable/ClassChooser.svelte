<script lang="ts">
  import { Check, X } from "@lucide/svelte";
  import { onMount } from "svelte";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import {
    clock,
    type ClassOption,
    type GridLesson,
    WEEKDAYS,
  } from "#lib/timetable/week.js";
  import { displayName } from "#lib/utils/formatting_utils.js";

  interface ClassChooserProps {
    lesson: GridLesson;
    /** The block it belongs to, to open beside. */
    anchor: DOMRect;
    onpick: (option: ClassOption) => void;
    /** The class being pointed at, so the grid can show where else it meets. */
    onpoint: (option: ClassOption | null) => void;
    onclose: () => void;
  }
  const { lesson, anchor, onpick, onpoint, onclose }: ClassChooserProps =
    $props();

  const id = $props.id();
  let popover: HTMLDivElement | undefined = $state();
  let position = $state("");
  const GAP = 8;
  const openedAt = window.scrollY;

  onMount(() => {
    popover!.showPopover();
    // On a phone it is a sheet at the bottom, where a thumb reaches and the day stays visible
    if (window.matchMedia("(min-width: 768px)").matches) {
      const { width, height } = popover!.getBoundingClientRect();
      const fitsRight = anchor.right + GAP + width <= window.innerWidth - GAP;
      const left = fitsRight
        ? anchor.right + GAP
        : Math.max(GAP, anchor.left - GAP - width);
      const top = Math.max(
        GAP,
        Math.min(anchor.top, window.innerHeight - GAP - height),
      );
      position = `left: ${left}px; top: ${top}px`;
    }
    const rows = popover!.querySelectorAll<HTMLButtonElement>("li button");
    const current = lesson.options.findIndex((o) => o.selected);
    rows[Math.max(0, current)]?.focus({ preventScroll: true });
    if (current > 0) rows[current].scrollIntoView({ block: "nearest" });
  });

  const peopleIn = (option: ClassOption) =>
    option.people
      .map((p) => displayName(p, $currentUserInformation.userId))
      .join(", ");
</script>

<!-- Scrolling would leave it behind the block it belongs to. The event also comes late for a scroll
     that ended before this opened, so check that the page moved -->
<svelte:window
  onscroll={() => window.scrollY !== openedAt && popover?.hidePopover()}
/>

<!-- The toggle event comes late: by then another chooser may have replaced this one, unbinding it -->
<div
  bind:this={popover}
  popover="auto"
  role="dialog"
  aria-labelledby="{id}-heading"
  class="fixed inset-auto m-0 max-h-[min(24rem,70dvh)] flex-col border-[1.5px] border-base-content/80 bg-base-100 p-0 text-sm text-base-content shadow-lg open:flex max-md:inset-x-0 max-md:bottom-0 max-md:w-full max-md:max-w-none max-md:rounded-t-box md:w-72 md:rounded-box"
  style={position}
  ontoggle={(e) => e.newState === "closed" && popover && onclose()}
>
  <div class="flex items-start justify-between gap-2 py-2 pr-2 pl-3">
    <h3 id="{id}-heading" class="pt-1 leading-tight">
      <span class="font-display font-medium"
        >{lesson.moduleCode}
        {lesson.lesson.lessonType.toLowerCase()}</span
      >
      <span class="block text-xs text-base-content/80">
        {WEEKDAYS[lesson.day]}
        {clock(lesson.start)}–{clock(lesson.end)}
      </span>
    </h3>
    <button
      type="button"
      class="btn btn-circle btn-ghost btn-sm"
      aria-label="Close"
      onclick={() => popover?.hidePopover()}><X size={18} /></button
    >
  </div>
  <ul class="min-h-0 overflow-y-auto overscroll-contain px-1 pb-1">
    {#each lesson.options as option (option.classNo)}
      <li>
        <button
          type="button"
          class="flex w-full cursor-pointer items-center gap-2 rounded-field px-2 py-2 text-left hover:bg-base-200 focus-visible:outline-2 focus-visible:-outline-offset-2"
          aria-pressed={option.selected}
          onclick={() => {
            onpick(option);
            popover?.hidePopover();
          }}
          onpointerenter={() => onpoint(option)}
          onpointerleave={() => onpoint(null)}
          onfocus={() => onpoint(option)}
          onblur={() => onpoint(null)}
        >
          <Check
            size={16}
            class="shrink-0 {option.selected ? '' : 'invisible'}"
            aria-hidden="true"
          />
          <span class="min-w-0 flex-1 leading-tight">
            <span class="font-medium">{option.classNo}</span>
            <span class="text-base-content/80">{option.venue}</span>
            {#if option.alsoAt}
              <span class="block text-xs text-base-content/80"
                >also {option.alsoAt}</span
              >
            {/if}
            {#if option.people.length > 0}
              <span class="block text-xs text-base-content/80"
                >with {peopleIn(option)}</span
              >
            {/if}
          </span>
          {#if option.people.length > 0}
            <BlobHuddle profiles={option.people.slice(0, 3)} size={1.5} />
          {/if}
        </button>
      </li>
    {/each}
  </ul>
</div>
