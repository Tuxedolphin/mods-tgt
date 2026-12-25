<script lang="ts">
  import { ArrowRightLeft, TriangleAlert } from "@lucide/svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import type { Placement } from "#lib/timetable/layout.js";
  import {
    BLOCK_PADDING_PX,
    CODE_GLYPH_EM,
    CODE_MAX_PX,
    CODE_MIN_PX,
    clock,
    lessonId,
    type GridLesson,
    WEEKDAYS,
  } from "#lib/timetable/week.js";
  import { LESSON_TYPE_ABBREV } from "#lib/utils/nusmods_parser.js";
  import { displayName } from "#lib/utils/formatting_utils.js";
  import BlobHuddle from "#lib/components/Profile/BlobHuddle.svelte";

  interface LessonBlockProps {
    placement: Placement<GridLesson>;
    hours: { start: number; end: number };
    canEdit: boolean;
    showOwner: boolean;
    /** Another meeting of the class being pointed at. */
    linked?: boolean;
    /** Steps back while another class's meetings are being shown. */
    faded?: boolean;
    /** A class the viewer isn't in, drawn lightly behind the ones they are. */
    quiet?: boolean;
    onpress: (lesson: GridLesson, block: HTMLElement) => void;
    /** The pointer or focus came to this block, or left it. */
    onpoint: (lesson: GridLesson | null) => void;
    /** Kept times this class runs into. */
    runsInto?: readonly string[];
    /** A suggestion being tried out puts this class here. */
    moved?: boolean;
  }
  const {
    placement,
    hours,
    canEdit,
    showOwner,
    linked = false,
    faded = false,
    quiet = false,
    onpress,
    onpoint,
    runsInto = [],
    moved = false,
  }: LessonBlockProps = $props();

  const lesson = $derived(placement.item);
  const dayMinutes = $derived((hours.end - hours.start) * 60);
  const top = $derived(((lesson.start - hours.start * 60) / dayMinutes) * 100);
  const height = $derived(((lesson.end - lesson.start) / dayMinutes) * 100);
  const left = $derived((placement.column / placement.columns) * 100);
  const width = $derived((placement.span / placement.columns) * 100);

  const MAX_BADGES = 3;
  /** A class together is what people come to find, so its blobs are larger where they fit. */
  const sharedForLong = $derived(
    !quiet && lesson.owners.length > 1 && lesson.end - lesson.start >= 120,
  );
  const ownerNames = $derived(
    lesson.owners
      .map((o) => {
        const name = displayName(
          o.profile,
          $currentUserInformation.userId,
          o.isTa ? "Someone" : "",
        );
        return o.isTa ? `${name} (TA)` : name;
      })
      .filter(Boolean),
  );
  const codeParts = $derived(
    /^([A-Z]+\d+)([A-Z]+)$/.exec(lesson.moduleCode)?.slice(1) ?? [
      lesson.moduleCode,
    ],
  );
  const taught = $derived(lesson.owners.some((o) => o.isTa));
  /** Classes to pick from here, beyond the one already drawn. */
  const others = $derived(lesson.options.filter((o) => !o.selected).length);
  /** Stands for several classes, so it names none of them. */
  const several = $derived(lesson.isChoice && others > 1);
  const classLabel = $derived(
    several
      ? `×${others}`
      : lesson.classNos.join(", ") +
          (!lesson.isChoice && others > 0 ? ` +${others}` : ""),
  );
  const pickHint = $derived.by(() => {
    if (others === 0) return "";
    return lesson.isChoice && !several
      ? "click to switch to this class"
      : "click to see the classes";
  });
  const description = $derived(
    [
      `${lesson.moduleCode} ${lesson.moduleName}`.trim(),
      several
        ? `${lesson.lesson.lessonType}, ${others} classes`
        : `${lesson.lesson.lessonType} ${lesson.classNos.join(", ")}`,
      `${WEEKDAYS[lesson.day]} ${clock(lesson.start)}–${clock(lesson.end)}`,
      lesson.alsoAt ? `also ${lesson.alsoAt}` : "",
      several ? "" : lesson.lesson.venue,
      ownerNames.join(", "),
      runsInto.length > 0 ? `runs into ${runsInto.join(", ")}` : "",
      moved ? "suggested class" : "",
      pickHint,
    ]
      .filter(Boolean)
      .join(" · "),
  );
</script>

<button
  type="button"
  class="group @container absolute rounded-lg p-px text-left focus-visible:z-10 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-base-content disabled:cursor-default {faded
    ? 'opacity-35 transition-opacity delay-100'
    : 'transition-opacity'}"
  style:top="{top}%"
  style:height="{height}%"
  style:left="{left}%"
  style:width="{width}%"
  disabled={!canEdit}
  data-lesson={lessonId(
    lesson.timetableId,
    lesson.moduleCode,
    lesson.lesson.lessonType,
  )}
  title={description}
  aria-label={description}
  onclick={(e) => onpress(lesson, e.currentTarget)}
  onpointerenter={(e) => e.pointerType === "mouse" && onpoint(lesson)}
  onpointerleave={() => onpoint(null)}
  onfocus={(e) => e.currentTarget.matches(":focus-visible") && onpoint(lesson)}
  onblur={() => onpoint(null)}
>
  <!-- A class to switch to, or a quiet one, fades only its colour, so its text keeps full contrast -->
  <div
    class="relative isolate flex h-full w-full flex-col overflow-hidden rounded-lg px-1 py-0.5 leading-tight {moved
      ? 'inset-ring-2 inset-ring-ink'
      : ''} {quiet
      ? 'border border-base-content/30 bg-base-100 text-base-content'
      : `border-[1.5px] border-ink text-ink ${lesson.isChoice ? 'border-dashed bg-white' : lesson.colour}`}"
  >
    {#if lesson.isChoice || quiet}
      <span
        class="absolute inset-0 -z-10 transition-opacity {quiet
          ? 'opacity-25 group-hover:opacity-40'
          : `group-hover:opacity-80 ${linked ? 'opacity-80' : 'opacity-40'}`} {lesson.colour}"
        aria-hidden="true"
      ></span>
    {/if}
    <!-- Scaled to fit the column on one line. "CS21…" can't be told apart from its neighbours, so a
         code still too long wraps, before its letter suffix where it has one -->
    <span
      class="line-clamp-2 shrink-0 font-display font-medium wrap-anywhere"
      style:font-size="clamp({CODE_MIN_PX}px, calc((100cqw - {BLOCK_PADDING_PX}px)
      / {lesson.moduleCode.length * CODE_GLYPH_EM}), {CODE_MAX_PX}px)"
      >{codeParts[0]}{#if codeParts[1]}<wbr />{codeParts[1]}{/if}</span
    >
    <!-- Wraps in a narrow column: the class number is what tells two choices apart, and what it takes
         to join a friend's class -->
    <span
      class="line-clamp-2 shrink-0 text-[11px] wrap-anywhere {quiet
        ? 'hidden @[4rem]:[display:-webkit-box]'
        : ''}"
    >
      {LESSON_TYPE_ABBREV[lesson.lesson.lessonType] ?? lesson.lesson.lessonType}
      {classLabel}
    </span>
    {#if !several && !quiet}
      <span class="hidden truncate text-[11px] @[5rem]:block">
        {lesson.lesson.venue}
      </span>
    {/if}
    {#if taught}
      <span class="text-[11px] font-medium">TA</span>
    {/if}
    {#if moved || runsInto.length > 0}
      <span
        class="absolute right-0.5 bottom-0.5 flex gap-0.5 rounded-full bg-white p-0.5 text-ink"
        aria-hidden="true"
      >
        {#if moved}<ArrowRightLeft size={12} strokeWidth={2.5} />{/if}
        {#if runsInto.length > 0}<TriangleAlert
            size={12}
            strokeWidth={2.5}
          />{/if}
      </span>
    {/if}
    {#if showOwner}
      <span class="mt-auto hidden shrink-0 items-end @[2.25rem]:flex">
        <BlobHuddle
          profiles={lesson.owners.slice(0, MAX_BADGES).map((o) => o.profile)}
          size={sharedForLong ? 2 : 1.375}
        />
        {#if lesson.owners.length > MAX_BADGES}
          <span class="shrink-0 font-display text-[10px] font-medium"
            >+{lesson.owners.length - MAX_BADGES}</span
          >
        {/if}
      </span>
    {/if}
  </div>
</button>
