import type { LessonKey, TimetableModule } from "#lib/types/db_raw_types.js";
import type { Module, RawLesson } from "#lib/types/modules.js";
import { distinctBy } from "#lib/utils/collections.js";
import { isTaught } from "./modules";
import { includesMeeting, slotOf } from "./slots";
import { clock, isRoom, semesterLessons, toMinutes } from "./week";

export interface Clash {
  /** The two modules, or one twice when its own classes overlap. */
  modules: [string, string];
  kind: "class" | "exam";
  /** "Thu 14:00", or "3 May 14:00" for an exam. */
  when: string;
}

// A few modules give dates instead of week numbers; assume those can meet in any week
const shareAWeek = ({ weeks: a }: RawLesson, { weeks: b }: RawLesson) =>
  !Array.isArray(a) || !Array.isArray(b) || a.some((week) => b.includes(week));

/** Classes of one module held as one, in the same room at the same time, which a TA can teach at once. */
const heldTogether = (a: RawLesson, b: RawLesson) =>
  isRoom(a.venue) &&
  a.venue === b.venue &&
  slotOf(a) === slotOf(b) &&
  JSON.stringify(a.weeks) === JSON.stringify(b.weeks);

const examTime = new Intl.DateTimeFormat("en-SG", {
  timeZone: "Asia/Singapore",
  day: "numeric",
  month: "short",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
});

/**
 * Classes and exams in one timetable that are on at the same time, each pair of modules once per
 * time. Classes in `skipped` don't count, but their modules' exams still do.
 */
export function clashesIn(
  metaData: readonly TimetableModule[],
  modules: ReadonlyMap<string, Module>,
  semester: number,
  skipped: readonly LessonKey[] = [],
): Clash[] {
  const attended = metaData.filter(
    (m) =>
      m.isTa ||
      !skipped.some(
        (s) => s.moduleCode === m.moduleCode && s.lessonType === m.lessonType,
      ),
  );
  const meetings = distinctBy(
    attended.flatMap((stored) =>
      semesterLessons(modules.get(stored.moduleCode), semester)
        .filter((lesson) => includesMeeting(stored, lesson))
        .map((lesson) => ({
          code: stored.moduleCode,
          lesson,
          start: toMinutes(lesson.startTime),
          end: toMinutes(lesson.endTime),
        })),
    ),
    // NUSMods lists a class once per venue or set of weeks; those are still one class
    ({ code, lesson }) =>
      `${code}|${lesson.lessonType}|${lesson.classNo}|${slotOf(lesson)}|${JSON.stringify(lesson.weeks)}`,
  );
  const clashes: Clash[] = [];
  meetings.forEach((a, i) => {
    for (const b of meetings.slice(i + 1)) {
      const sameClass =
        a.code === b.code &&
        a.lesson.lessonType === b.lesson.lessonType &&
        (a.lesson.classNo === b.lesson.classNo ||
          heldTogether(a.lesson, b.lesson));
      if (
        sameClass ||
        a.lesson.day !== b.lesson.day ||
        a.start >= b.end ||
        b.start >= a.end ||
        !shareAWeek(a.lesson, b.lesson)
      ) {
        continue;
      }
      clashes.push({
        modules: [a.code, b.code],
        kind: "class",
        when: `${a.lesson.day.slice(0, 3)} ${clock(Math.max(a.start, b.start))}`,
      });
    }
  });

  // Whoever teaches a module doesn't sit its exam
  const exams = [...new Set(metaData.map((m) => m.moduleCode))]
    .filter((code) => !isTaught(metaData, code))
    .flatMap((code) => {
      const { examDate, examDuration } =
        modules.get(code)?.semesterData.find((s) => s.semester === semester) ??
        {};
      if (!examDate) return [];
      const start = Date.parse(examDate);
      return [{ code, start, end: start + (examDuration ?? 120) * 60_000 }];
    });
  exams.forEach((a, i) => {
    for (const b of exams.slice(i + 1)) {
      if (a.start >= b.end || b.start >= a.end) continue;
      clashes.push({
        modules: [a.code, b.code],
        kind: "exam",
        when: examTime.format(Math.max(a.start, b.start)).replace(",", ""),
      });
    }
  });
  return distinctBy(clashes, (c) => `${c.modules.join()}|${c.kind}|${c.when}`);
}
