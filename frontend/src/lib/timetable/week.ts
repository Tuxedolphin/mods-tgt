import type { LessonInfo } from "#lib/shared/shared.svelte.js";
import type {
  Profile,
  TimetableDetailedResponse,
} from "#lib/types/db_raw_types.js";
import type { Module, RawLesson } from "#lib/types/modules.js";
import {
  default_colour_fallback,
  module_palette,
} from "#lib/utils/formatting_utils.js";

export const WEEKDAYS = [
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
] as const;

export type ColourMode = "module" | "person";

/** Paper, drawn behind a class several people share when colouring by person; their blobs say who. */
export const SHARED_LESSON_COLOUR = "bg-white";

/** Height of one hour in the grid and its loading skeleton. */
export const HOUR_HEIGHT_REM = 4.5;

// A module code is scaled to fit its block on one line, between these sizes. The glyph width is the
// widest average across every NUSMods code in the display font; the padding is the block's border and inset
export const CODE_GLYPH_EM = 0.67;
export const CODE_MIN_PX = 8.5;
export const CODE_MAX_PX = 12;
export const BLOCK_PADDING_PX = 12;

/** Narrowest lesson column that still fits a seven-character code at the smallest size; longer codes wrap. */
export const MIN_LESSON_REM =
  (7 * CODE_GLYPH_EM * CODE_MIN_PX + BLOCK_PADDING_PX) / 16;

export interface LessonOwner {
  timetableId: string;
  profile: Profile;
}

export interface GridLesson {
  key: string;
  /** Index into {@link WEEKDAYS}. */
  day: number;
  /** Minutes from midnight. */
  start: number;
  end: number;
  moduleCode: string;
  moduleName: string;
  lesson: RawLesson;
  /** Everyone taking this class, in timetable order. */
  owners: LessonOwner[];
  /** The timetable a click changes: the viewer's own if they take this class. */
  timetableId: string;
  colour: string;
  /** Another class the user could switch to, shown faded while choosing. */
  isChoice: boolean;
}

export function toMinutes(time: string): number {
  return Number(time.slice(0, 2)) * 60 + Number(time.slice(2, 4));
}

/** Minutes from midnight as 24-hour time. */
export const clock = (minutes: number): string =>
  `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;

/**
 * One colour per module across a room, by the order modules appear so they stay stable as
 * lessons change. Built from every timetable, so hiding someone doesn't recolour the rest.
 */
export function moduleColours(
  timetables: readonly TimetableDetailedResponse[],
): Map<string, string> {
  const codes = new Set(
    timetables.flatMap((t) => t.metaData.map((m) => m.moduleCode)),
  );
  return new Map(
    [...codes].map((code, i) => [
      code,
      module_palette[i % module_palette.length],
    ]),
  );
}

interface BuildOptions {
  timetables: TimetableDetailedResponse[];
  modules: ReadonlyMap<string, Module>;
  semester: number;
  colourMode: ColourMode;
  /** The lesson being changed; its other classes are added as choices. */
  choice?: LessonInfo;
  /** The viewer, whose timetable a shared class edits. */
  currentUserId?: string;
  /** Room-wide module colours; defaults to those of `timetables`. */
  colours?: ReadonlyMap<string, string>;
}

/** Every lesson to draw this week. Modules whose NUSMods data is missing are skipped. */
export function buildLessons({
  timetables,
  modules,
  semester,
  colourMode,
  choice,
  currentUserId,
  colours = moduleColours(timetables),
}: BuildOptions): GridLesson[] {
  const lessons: GridLesson[] = [];
  // One block per class: people sharing a class share it, and NUSMods listing a class twice at
  // the same time (different weeks or venues) adds the venue instead of a second block
  const byKey = new Map<string, GridLesson>();
  const personColour = (profile: Profile) =>
    profile.colour ?? default_colour_fallback;

  const add = (
    timetable: TimetableDetailedResponse,
    moduleCode: string,
    lesson: RawLesson,
    isChoice: boolean,
  ) => {
    const day = WEEKDAYS.indexOf(lesson.day as (typeof WEEKDAYS)[number]);
    if (day === -1) return;
    const key = [
      // Choices belong to the one timetable being changed
      isChoice ? timetable.id : "",
      moduleCode,
      lesson.lessonType,
      lesson.classNo,
      lesson.day,
      lesson.startTime,
      lesson.endTime,
      isChoice,
    ].join("|");
    const owner = { timetableId: timetable.id, profile: timetable.profile };
    const existing = byKey.get(key);
    if (existing) {
      if (!existing.lesson.venue.split(", ").includes(lesson.venue)) {
        existing.lesson = {
          ...existing.lesson,
          venue: `${existing.lesson.venue}, ${lesson.venue}`,
        };
      }
      if (!existing.owners.some((o) => o.timetableId === timetable.id)) {
        existing.owners.push(owner);
        if (timetable.profile.userId === currentUserId) {
          existing.timetableId = timetable.id;
        }
        if (colourMode === "person") existing.colour = SHARED_LESSON_COLOUR;
      }
      return;
    }
    const gridLesson: GridLesson = {
      key,
      day,
      start: toMinutes(lesson.startTime),
      end: toMinutes(lesson.endTime),
      moduleCode,
      moduleName: modules.get(moduleCode)?.title ?? "",
      lesson,
      owners: [owner],
      timetableId: timetable.id,
      colour:
        colourMode === "module"
          ? (colours.get(moduleCode) ?? module_palette[0])
          : personColour(timetable.profile),
      isChoice,
    };
    byKey.set(key, gridLesson);
    lessons.push(gridLesson);
  };

  for (const timetable of timetables) {
    for (const selected of timetable.metaData) {
      const slots = semesterLessons(modules.get(selected.moduleCode), semester);
      for (const lesson of slots) {
        if (
          lesson.lessonType === selected.lessonType &&
          lesson.classNo === selected.lessonNo
        ) {
          add(timetable, selected.moduleCode, lesson, false);
        }
      }
    }

    if (choice?.moduleCode && choice.selectedTimetableId === timetable.id) {
      const slots = semesterLessons(modules.get(choice.moduleCode), semester);
      for (const lesson of slots) {
        if (
          lesson.lessonType === choice.lessonType &&
          lesson.classNo !== choice.classNo
        ) {
          add(timetable, choice.moduleCode, lesson, true);
        }
      }
    }
  }

  return lessons;
}

function semesterLessons(
  module: Module | undefined,
  semester: number,
): readonly RawLesson[] {
  return (
    module?.semesterData.find((s) => s.semester === semester)?.timetable ?? []
  );
}

const DEFAULT_START_HOUR = 8;
const DEFAULT_END_HOUR = 18;

/** Hours to draw: a normal school day, stretched to fit anything earlier or later. */
export function visibleHours(
  lessons: readonly Pick<GridLesson, "start" | "end">[],
): {
  start: number;
  end: number;
} {
  let start = DEFAULT_START_HOUR;
  let end = DEFAULT_END_HOUR;
  for (const lesson of lessons) {
    start = Math.min(start, Math.floor(lesson.start / 60));
    end = Math.max(end, Math.ceil(lesson.end / 60));
  }
  return { start, end };
}

const LUNCH_START = 11 * 60;
const LUNCH_END = 14 * 60;
const MIN_LUNCH = 60;

/**
 * The longest stretch around lunch when nobody has a lesson, per day. Days without lessons are
 * left out: nobody is on campus to eat with.
 */
export function lunchesTogether(
  lessons: readonly GridLesson[],
): Map<number, { start: number; end: number }> {
  const lunches = new Map<number, { start: number; end: number }>();
  for (const day of new Set(lessons.map((l) => l.day))) {
    const busy = lessons
      .filter((l) => l.day === day)
      .sort((a, b) => a.start - b.start);
    let free = LUNCH_START;
    let best = { start: 0, end: 0 };
    for (const next of [...busy, { start: LUNCH_END, end: LUNCH_END }]) {
      const end = Math.min(next.start, LUNCH_END);
      if (end - free > best.end - best.start) best = { start: free, end };
      free = Math.max(free, next.end);
    }
    if (best.end - best.start >= MIN_LUNCH) lunches.set(day, best);
  }
  return lunches;
}

/** Monday to Friday, plus Saturday when something is on. */
export function visibleDays(
  lessons: readonly Pick<GridLesson, "day">[],
): number {
  return lessons.some((l) => l.day === 5) ? 6 : 5;
}
