<script lang="ts">
  import { Check } from "@lucide/svelte";
  import { onMount } from "svelte";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import type { ClassOption, GridLesson } from "#lib/timetable/week.js";
  import { displayName } from "#lib/utils/formatting_utils.js";
  import BlockPopover from "./BlockPopover.svelte";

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

  let list: HTMLUListElement | undefined = $state();

  onMount(() => {
    const rows = list!.querySelectorAll("button");
    const current = lesson.options.findIndex((o) => o.selected);
    rows[Math.max(0, current)]?.focus({ preventScroll: true });
    if (current > 0) rows[current].scrollIntoView({ block: "nearest" });
  });

  const peopleIn = (option: ClassOption) =>
    option.people
      .map((p) => displayName(p, $currentUserInformation.userId))
      .join(", ");
</script>

<BlockPopover
  heading="{lesson.moduleCode} {lesson.lesson.lessonType.toLowerCase()}"
  time={lesson}
  {anchor}
  {onclose}
>
  {#snippet children(close)}
    <ul
      bind:this={list}
      class="min-h-0 overflow-y-auto overscroll-contain px-1 pb-1"
    >
      {#each lesson.options as option (option.classNo)}
        <li>
          <button
            type="button"
            class="flex w-full cursor-pointer items-center gap-2 rounded-field px-2 py-2 text-left hover:bg-base-200 focus-visible:outline-2 focus-visible:-outline-offset-2"
            aria-pressed={option.selected}
            onclick={() => {
              onpick(option);
              close();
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
  {/snippet}
</BlockPopover>
