import { get } from "svelte/store";
import { currentlySelectedMods } from "#lib/shared/shared.svelte.js";
import { roomHub } from "#lib/stores/roomHub.js";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { RawLesson } from "#lib/types/modules.js";
import { includesMeeting, slotOf } from "./slots";

/** A module's first class of each lesson type, so a new module starts with a full set. */
export function withModule(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessons: readonly RawLesson[],
  colour: string,
): TimetableModule[] {
  const firstOfType = new Map<string, RawLesson>();
  for (const lesson of lessons) {
    if (!firstOfType.has(lesson.lessonType)) {
      firstOfType.set(lesson.lessonType, lesson);
    }
  }
  return [
    ...metaData,
    ...[...firstOfType.values()].map((lesson) => ({
      moduleCode,
      lessonType: lesson.lessonType,
      lessonNo: lesson.classNo,
      colour,
    })),
  ];
}

export function withoutModule(
  metaData: readonly TimetableModule[],
  moduleCode: string,
): TimetableModule[] {
  return metaData.filter((m) => m.moduleCode !== moduleCode);
}

export function withClass(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessonType: string,
  classNo: string,
): TimetableModule[] {
  return metaData.map((m) =>
    m.moduleCode === moduleCode && m.lessonType === lessonType
      ? { ...m, lessonNo: classNo }
      : m,
  );
}

export const isTaught = (
  metaData: readonly TimetableModule[],
  moduleCode: string,
): boolean => metaData.some((m) => m.moduleCode === moduleCode && m.isTa);

/**
 * Switches a module between taken and taught, keeping its classes. Going back to taken keeps one
 * class of each type, the one with the most meetings taught, and fills in the types not taught.
 */
export function withTeaching(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessons: readonly RawLesson[],
  teaching: boolean,
): TimetableModule[] {
  const own = metaData.filter((m) => m.moduleCode === moduleCode);
  const colour = own[0]?.colour ?? "";
  const meetings = lessons.filter((l) =>
    own.some((m) => includesMeeting(m, l)),
  );
  let changed: TimetableModule[];
  if (teaching) {
    changed = meetings
      .filter(
        (l, i) =>
          meetings.findIndex(
            (o) =>
              o.lessonType === l.lessonType &&
              o.classNo === l.classNo &&
              slotOf(o) === slotOf(l),
          ) === i,
      )
      .map((l) => ({
        moduleCode,
        lessonType: l.lessonType,
        lessonNo: l.classNo,
        colour,
        isTa: true,
        slot: slotOf(l),
      }));
  } else {
    const taught = (l: RawLesson) =>
      meetings.filter(
        (m) => m.lessonType === l.lessonType && m.classNo === l.classNo,
      ).length;
    changed = withModule(
      [],
      moduleCode,
      lessons.toSorted((a, b) => taught(b) - taught(a)),
      colour,
    );
  }
  // Nothing on NUSMods to go by, so leave the module as it was
  if (changed.length === 0) return [...metaData];
  const at = metaData.findIndex((m) => m.moduleCode === moduleCode);
  return withoutModule(metaData, moduleCode).toSpliced(at, 0, ...changed);
}

/** Adds or drops one meeting of a module being taught. The last one stays, or the module would vanish. */
export function withTaughtMeeting(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessons: readonly RawLesson[],
  lesson: Pick<RawLesson, "lessonType" | "classNo"> & { slot: string },
): TimetableModule[] {
  // Older links name whole classes; split them up so one meeting can go
  const meetings = withTeaching(metaData, moduleCode, lessons, true);
  const same = (m: TimetableModule) =>
    m.moduleCode === moduleCode &&
    m.lessonType === lesson.lessonType &&
    m.lessonNo === lesson.classNo &&
    m.slot === lesson.slot;
  if (!meetings.some(same)) {
    return [
      ...meetings,
      {
        moduleCode,
        lessonType: lesson.lessonType,
        lessonNo: lesson.classNo,
        colour: meetings.find((m) => m.moduleCode === moduleCode)?.colour ?? "",
        isTa: true,
        slot: lesson.slot,
      },
    ];
  }
  const left = meetings.filter((m) => !same(m));
  return left.some((m) => m.moduleCode === moduleCode) ? left : meetings;
}

/**
 * Applies a change to one timetable's modules, shows it straight away and sends it to the room.
 * Resolves false if the timetable isn't open here or the room refused the change.
 */
export async function saveModules(
  timetableId: string,
  name: string,
  change: (metaData: readonly TimetableModule[]) => TimetableModule[],
): Promise<boolean> {
  const current = get(currentlySelectedMods).find((t) => t.id === timetableId);
  if (!current) return false;
  const metaData = change(current.metaData);
  currentlySelectedMods.update((all) =>
    all.map((t) => (t.id === timetableId ? { ...t, metaData } : t)),
  );
  return roomHub.edit("UpdateTimetable", timetableId, {
    Name: name,
    MetaData: metaData,
  });
}
