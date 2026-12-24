import { get } from "svelte/store";
import { currentlySelectedMods } from "#lib/shared/shared.svelte.js";
import { notify } from "#lib/stores/toasts.js";
import type {
  KeptTime,
  LessonChange,
  LessonKey,
  SolutionIssue,
  SolveResponse,
  TimetableDetailedResponse,
} from "#lib/types/db_raw_types.js";
import { saveModules, withClass } from "./modules";

export const movedKey = (
  timetableId: string,
  moduleCode: string,
  lessonType: string,
) => `${timetableId}|${moduleCode}|${lessonType}`;

/** The timetables as they would be with the changes made. */
export function withChanges(
  timetables: readonly TimetableDetailedResponse[],
  changes: readonly LessonChange[],
): TimetableDetailedResponse[] {
  return timetables.map((t) => ({
    ...t,
    metaData: changes
      .filter((c) => c.timetableId === t.id)
      .reduce(
        (metaData, c) => withClass(metaData, c.moduleCode, c.lessonType, c.to),
        t.metaData,
      ),
  }));
}

/** Whether the timetables or kept times have changed since the suggestion was made, so it may no longer fit. */
export function isOutdated(
  { basedOn }: Pick<SolveResponse, "basedOn">,
  timetables: readonly TimetableDetailedResponse[],
  keptTimes: readonly Pick<KeptTime, "id">[],
): boolean {
  const sameMembers = (a: string[], b: string[]) =>
    a.length === b.length && a.every((x) => b.includes(x));
  const classId = (
    { moduleCode, lessonType }: LessonKey,
    classNo: string,
    slot?: string | null,
  ) => `${moduleCode}|${lessonType}|${classNo}|${slot ?? ""}`;

  return (
    !sameMembers(
      basedOn.keptTimes,
      keptTimes.map((k) => k.id),
    ) ||
    Object.entries(basedOn.timetables).some(([id, classes]) => {
      const now = timetables.find((t) => t.id === id);
      return (
        !now ||
        !sameMembers(
          classes.map((c) => classId(c, c.classNo, c.slot)),
          now.metaData.map((m) => classId(m, m.lessonNo, m.slot)),
        )
      );
    })
  );
}

export function describeIssue(issue: SolutionIssue): string {
  const lesson = `${issue.moduleCode} ${issue.lessonType.toLowerCase()}`;
  switch (issue.kind) {
    case "clash":
      return `${lesson} clashes with ${issue.detail}`;
    case "keptTime":
      return `${lesson} runs into “${issue.detail}”`;
    case "dayOff":
      return `${lesson} is on ${issue.detail}`;
    case "tooEarly":
      return `${lesson} starts earlier than you like`;
    case "tooLate":
      return `${lesson} ends later than you like`;
  }
}

/** Makes the changes one timetable at a time, and returns those the room accepted. */
async function move(changes: readonly LessonChange[]): Promise<LessonChange[]> {
  const moved: LessonChange[] = [];
  for (const id of new Set(changes.map((c) => c.timetableId))) {
    const timetable = get(currentlySelectedMods).find((t) => t.id === id);
    if (!timetable) continue;
    const own = changes.filter((c) => c.timetableId === id);
    const saved = await saveModules(
      id,
      timetable.name,
      () => withChanges([timetable], own)[0].metaData,
    );
    if (!saved) break;
    moved.push(...own);
  }
  return moved;
}

/** Puts back every class that hasn't been moved again since. */
function moveBack(changes: readonly LessonChange[]) {
  const timetables = get(currentlySelectedMods);
  void move(
    changes
      .filter((c) =>
        timetables
          .find((t) => t.id === c.timetableId)
          ?.metaData.some(
            (m) =>
              m.moduleCode === c.moduleCode &&
              m.lessonType === c.lessonType &&
              m.lessonNo === c.to,
          ),
      )
      .map((c) => ({ ...c, from: c.to, to: c.from })),
  );
}

/**
 * Makes the changes as ordinary edits, and offers to take back whatever was made. Resolves false
 * if the room refused any of them. `message` replaces the usual count of classes moved.
 */
export async function applyChanges(
  changes: readonly LessonChange[],
  message?: string,
): Promise<boolean> {
  const moved = await move(changes);
  const complete = moved.length === changes.length;
  if (moved.length > 0) {
    const count = complete
      ? moved.length
      : `${moved.length} of ${changes.length}`;
    notify.info(
      message ??
        `Moved ${count} ${changes.length === 1 ? "class" : "classes"}.`,
      { label: "Undo", run: () => moveBack(moved) },
    );
  }
  return complete;
}
