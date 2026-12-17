import { get } from "svelte/store";
import { currentlySelectedMods } from "$lib/shared/shared.svelte";
import { notify } from "$lib/stores/toasts";
import type {
  LessonChange,
  SolutionIssue,
  TimetableDetailedResponse,
} from "$lib/types/db_raw_types";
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

/** Whether someone has edited a class since the suggestion was made, so it may no longer fit. */
export function isOutdated(
  timetables: readonly TimetableDetailedResponse[],
  changes: readonly LessonChange[],
): boolean {
  return changes.some(
    (c) =>
      !timetables
        .find((t) => t.id === c.timetableId)
        ?.metaData.some(
          (m) =>
            m.moduleCode === c.moduleCode &&
            m.lessonType === c.lessonType &&
            m.lessonNo === c.from,
        ),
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

async function move(changes: readonly LessonChange[]): Promise<boolean> {
  for (const id of new Set(changes.map((c) => c.timetableId))) {
    const timetable = get(currentlySelectedMods).find((t) => t.id === id);
    if (!timetable) continue;
    const saved = await saveModules(id, timetable.name, () => [
      ...withChanges(
        get(currentlySelectedMods).filter((t) => t.id === id),
        changes,
      )[0].metaData,
    ]);
    if (!saved) return false;
  }
  return true;
}

/** Makes the changes as ordinary edits, and offers to take them back. */
export async function applyChanges(
  changes: readonly LessonChange[],
): Promise<boolean> {
  if (!(await move(changes))) return false;
  notify.info(
    `Moved ${changes.length} ${changes.length === 1 ? "class" : "classes"}.`,
    {
      label: "Undo",
      run: () => {
        const back = changes.map((c) => ({ ...c, from: c.to, to: c.from }));
        // A class moved again since stays where it was put
        void move(
          back.filter((c) => !isOutdated(get(currentlySelectedMods), [c])),
        );
      },
    },
  );
  return true;
}
