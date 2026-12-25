import { get } from "svelte/store";
import { currentlySelectedMods } from "#lib/shared/shared.svelte.js";
import { roomHub } from "#lib/stores/roomHub.js";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { Module, RawLesson } from "#lib/types/modules.js";
import { distinctBy } from "#lib/utils/collections.js";
import { hasClass, includesMeeting, NO_CLASS, slotOf } from "./slots";

/** A timetable's module codes as text, so what is loaded for them isn't loaded again when only a class changes. */
export const moduleCodesOf = (metaData: readonly TimetableModule[]): string =>
  [...new Set(metaData.map((m) => m.moduleCode))].join(",");

/**
 * A module's first class of each lesson type, so a new module starts with a full set. One without
 * classes is still added, to be listed and counted.
 */
export function withModule(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessons: readonly RawLesson[],
  colour: string,
): TimetableModule[] {
  if (lessons.length === 0) {
    return [...metaData, { moduleCode, ...NO_CLASS, colour }];
  }
  return [
    ...metaData,
    ...distinctBy(lessons, (l) => l.lessonType).map((lesson) => ({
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

/** Picks a first set of classes for a module added before NUSMods had any. */
export function withFirstClasses(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessons: readonly RawLesson[],
): TimetableModule[] {
  const own = metaData.filter((m) => m.moduleCode === moduleCode);
  if (own.length === 0 || own.some(hasClass)) return [...metaData];
  return withClasses(
    metaData,
    moduleCode,
    withModule([], moduleCode, lessons, own[0].colour),
  );
}

/** How many modules are taken and taught, and the credits of those taken; null until all are known. */
export function moduleTotals(
  metaData: readonly TimetableModule[],
  modules: ReadonlyMap<string, Pick<Module, "moduleCredit">>,
): { taken: number; taught: number; credits: number | null } {
  const codes = [...new Set(metaData.map((m) => m.moduleCode))];
  const taken = codes.filter((code) => !isTaught(metaData, code));
  return {
    taken: taken.length,
    taught: codes.length - taken.length,
    credits: taken.every((code) => modules.has(code))
      ? taken.reduce((sum, c) => sum + Number(modules.get(c)!.moduleCredit), 0)
      : null,
  };
}

export const isTaught = (
  metaData: readonly TimetableModule[],
  moduleCode: string,
): boolean => metaData.some((m) => m.moduleCode === moduleCode && m.isTa);

/** Swaps a module's classes where it stands, as the order of modules decides their colours. */
export function withClasses(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  classes: readonly TimetableModule[],
): TimetableModule[] {
  const at = metaData.findIndex((m) => m.moduleCode === moduleCode);
  if (at === -1) return [...metaData];
  return withoutModule(metaData, moduleCode).toSpliced(at, 0, ...classes);
}

/**
 * One module's classes as the single meetings someone teaches. A class NUSMods no longer lists at
 * its time is kept as it is, so an unrelated edit doesn't lose it.
 */
function asMeetings(
  classes: readonly TimetableModule[],
  lessons: readonly RawLesson[],
): TimetableModule[] {
  const meetings = classes.flatMap((stored) => {
    const listed = lessons.filter((l) => includesMeeting(stored, l));
    return listed.length === 0
      ? [{ ...stored, isTa: true }]
      : listed.map((l) => ({ ...stored, isTa: true, slot: slotOf(l) }));
  });
  return distinctBy(
    meetings,
    (m) => `${m.lessonType}|${m.lessonNo}|${m.slot ?? ""}`,
  );
}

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
  // Nothing on NUSMods to go by, so leave the module as it was
  if (own.length === 0 || lessons.length === 0) return [...metaData];
  if (teaching) {
    return withClasses(metaData, moduleCode, asMeetings(own, lessons));
  }

  const taught = (l: RawLesson) =>
    lessons.filter(
      (m) =>
        m.lessonType === l.lessonType &&
        m.classNo === l.classNo &&
        own.some((stored) => includesMeeting(stored, m)),
    ).length;
  return withClasses(
    metaData,
    moduleCode,
    withModule(
      [],
      moduleCode,
      lessons.toSorted((a, b) => taught(b) - taught(a)),
      own[0].colour,
    ),
  );
}

/** Adds or drops one meeting of a module being taught, or null if that would leave it with none. */
export function withTaughtMeeting(
  metaData: readonly TimetableModule[],
  moduleCode: string,
  lessons: readonly RawLesson[],
  meeting: Pick<TimetableModule, "lessonType" | "lessonNo"> & { slot: string },
): TimetableModule[] | null {
  const own = metaData.filter((m) => m.moduleCode === moduleCode);
  const meetings = asMeetings(own, lessons);
  const others = meetings.filter(
    (m) =>
      m.lessonType !== meeting.lessonType ||
      m.lessonNo !== meeting.lessonNo ||
      m.slot !== meeting.slot,
  );
  if (others.length === 0) return null;
  return withClasses(
    metaData,
    moduleCode,
    others.length < meetings.length
      ? others
      : [
          ...meetings,
          {
            moduleCode,
            lessonType: meeting.lessonType,
            lessonNo: meeting.lessonNo,
            slot: meeting.slot,
            isTa: true,
            colour: own[0]?.colour ?? "",
          },
        ],
  );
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
