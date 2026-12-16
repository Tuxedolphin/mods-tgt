import type { LessonInfo } from "$lib/shared/shared.svelte";
import type {
  Profile,
  TimetableDetailedResponse,
} from "$lib/types/db_raw_types";
import type { Module, RawLesson } from "$lib/types/modules";
import {
  default_colour_fallback,
  module_palette,
} from "$lib/utils/formatting_utils";

export const WEEKDAYS = [
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
] as const;

export type ColourMode = "module" | "person";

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
  timetableId: string;
  owner: Profile | undefined;
  colour: string;
  /** Another class the user could switch to, shown faded while choosing. */
  isChoice: boolean;
}

export function toMinutes(time: string): number {
  return Number(time.slice(0, 2)) * 60 + Number(time.slice(2, 4));
}

/** Colour of a module in a timetable, by the order modules were added so it stays stable. */
export function moduleColour(
  timetable: TimetableDetailedResponse,
  moduleCode: string,
): string {
  const codes = [...new Set(timetable.metaData.map((m) => m.moduleCode))];
  const index = Math.max(codes.indexOf(moduleCode), 0);
  return module_palette[index % module_palette.length];
}

interface BuildOptions {
  timetables: TimetableDetailedResponse[];
  modules: ReadonlyMap<string, Module>;
  semester: number;
  colourMode: ColourMode;
  hiddenUserIds?: readonly string[];
  /** The lesson being changed; its other classes are added as choices. */
  choice?: LessonInfo;
}

/** Every lesson to draw this week. Modules whose NUSMods data is missing are skipped. */
export function buildLessons({
  timetables,
  modules,
  semester,
  colourMode,
  hiddenUserIds = [],
  choice,
}: BuildOptions): GridLesson[] {
  const lessons: GridLesson[] = [];
  // NUSMods lists some classes twice at the same time, so repeats are numbered to keep keys unique
  const seen = new Map<string, number>();

  const add = (
    timetable: TimetableDetailedResponse,
    moduleCode: string,
    lesson: RawLesson,
    isChoice: boolean,
  ) => {
    const day = WEEKDAYS.indexOf(lesson.day as (typeof WEEKDAYS)[number]);
    if (day === -1) return;
    const key = [
      timetable.id,
      moduleCode,
      lesson.lessonType,
      lesson.classNo,
      lesson.day,
      lesson.startTime,
      isChoice,
    ].join("|");
    const repeat = seen.get(key) ?? 0;
    seen.set(key, repeat + 1);
    lessons.push({
      key: repeat ? `${key}|${repeat}` : key,
      day,
      start: toMinutes(lesson.startTime),
      end: toMinutes(lesson.endTime),
      moduleCode,
      moduleName: modules.get(moduleCode)?.title ?? "",
      lesson,
      timetableId: timetable.id,
      owner: timetable.profile,
      colour:
        colourMode === "module"
          ? moduleColour(timetable, moduleCode)
          : (timetable.profile.colour ?? default_colour_fallback),
      isChoice,
    });
  };

  for (const timetable of timetables) {
    if (hiddenUserIds.includes(timetable.profile.userId)) continue;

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

/** Hours to draw: a normal school day, stretched to fit any earlier or later lesson. */
export function visibleHours(lessons: readonly GridLesson[]): {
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

/** Monday to Friday, plus Saturday when something is on. */
export function visibleDays(lessons: readonly GridLesson[]): number {
  return lessons.some((l) => l.day === 5) ? 6 : 5;
}
