<script lang="ts">
  import { X } from "@lucide/svelte";
  import { onMount, type Snippet } from "svelte";
  import type { TimeRange } from "#lib/timetable/layout.js";
  import { clock, WEEKDAYS } from "#lib/timetable/week.js";

  interface BlockPopoverProps {
    heading: string;
    time: TimeRange & { day: number };
    /** The block it belongs to, to open beside. */
    anchor: DOMRect;
    onclose: () => void;
    /** What it lists, given a way to close it. */
    children: Snippet<[close: () => void]>;
  }
  const { heading, time, anchor, onclose, children }: BlockPopoverProps =
    $props();

  const id = $props.id();
  let popover: HTMLDivElement | undefined = $state();
  let position = $state("");
  const GAP = 8;
  const openedAt = window.scrollY;
  const close = () => popover?.hidePopover();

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
    // Opening a popover leaves focus on the block behind it
    const first =
      popover!.querySelector<HTMLElement>("li button") ??
      popover!.querySelector("button");
    first?.focus({ preventScroll: true });
  });
</script>

<!-- Scrolling would leave it behind the block it belongs to. The event also comes late for a scroll
     that ended before this opened, so check that the page moved -->
<svelte:window onscroll={() => window.scrollY !== openedAt && close()} />

<!-- The toggle event comes late: by then another one may have replaced this, unbinding it -->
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
      <span class="font-display font-medium">{heading}</span>
      <span class="block text-xs text-base-content/80">
        {WEEKDAYS[time.day]}
        {clock(time.start)}–{clock(time.end)}
      </span>
    </h3>
    <button
      type="button"
      class="btn btn-circle btn-ghost btn-sm"
      aria-label="Close"
      onclick={close}><X size={18} /></button
    >
  </div>
  {@render children(close)}
</div>
