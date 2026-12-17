import { get } from "svelte/store";
import { currentlySelectedMods } from "#lib/shared/shared.svelte.js";
import { roomHub } from "#lib/stores/roomHub.js";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { RawLesson } from "#lib/types/modules.js";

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
