<script lang="ts">
  import { TriangleAlert } from "@lucide/svelte";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import type { Crowd } from "#lib/timetable/focus.js";
  import { clock, type GridLesson } from "#lib/timetable/week.js";
  import { displayName } from "#lib/utils/formatting_utils.js";
  import BlockPopover from "./BlockPopover.svelte";

  interface CrowdListProps {
    crowd: Crowd;
    /** The block it belongs to, to open beside. */
    anchor: DOMRect;
    /** Starts changing a class; left out for someone who may only look. */
    onpick?: (lesson: GridLesson) => void;
    /** Labels of the kept times a class runs into. */
    runsInto: (lesson: GridLesson) => string[];
    onclose: () => void;
  }
  const { crowd, anchor, onpick, runsInto, onclose }: CrowdListProps = $props();

  const names = (lesson: GridLesson) =>
    lesson.owners
      .map(
        (o) =>
          displayName(o.profile, $currentUserInformation.userId, "Someone") +
          (o.isTa ? " (TA)" : ""),
      )
      .join(", ");
</script>

{#snippet details(lesson: GridLesson)}
  {@const kept = runsInto(lesson)}
  <span class="min-w-0 flex-1 leading-tight">
    <span class="font-display font-medium">{lesson.moduleCode}</span>
    <span class="text-base-content/80">
      {lesson.lesson.lessonType}
      {lesson.classNos.join(", ")}
    </span>
    <span class="block text-xs text-base-content/80">
      {clock(lesson.start)}–{clock(lesson.end)}{lesson.lesson.venue
        ? ` · ${lesson.lesson.venue}`
        : ""}
    </span>
    <span class="block text-xs text-base-content/80">{names(lesson)}</span>
    {#if kept.length > 0}
      <span class="flex items-center gap-1 text-xs font-medium">
        <TriangleAlert size={12} class="shrink-0" aria-hidden="true" />
        Runs into {kept.join(", ")}
      </span>
    {/if}
  </span>
  <BlobHuddle
    profiles={lesson.owners.slice(0, 3).map((o) => o.profile)}
    size={1.5}
  />
{/snippet}

<BlockPopover
  heading="{crowd.lessons.length} classes you aren't in"
  time={crowd}
  {anchor}
  {onclose}
>
  {#snippet children(close)}
    <ul class="min-h-0 overflow-y-auto overscroll-contain px-1 pb-1">
      {#each crowd.lessons as lesson (lesson.key)}
        <li>
          {#if onpick}
            <button
              type="button"
              class="flex w-full cursor-pointer items-center gap-2 rounded-field px-2 py-2 text-left hover:bg-base-200 focus-visible:outline-2 focus-visible:-outline-offset-2"
              title="Change this class"
              onclick={() => {
                onpick(lesson);
                close();
              }}
            >
              {@render details(lesson)}
            </button>
          {:else}
            <div class="flex items-center gap-2 px-2 py-2">
              {@render details(lesson)}
            </div>
          {/if}
        </li>
      {/each}
    </ul>
  {/snippet}
</BlockPopover>
