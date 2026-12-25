import type { GridLesson } from "./week";

/** Classes the viewer isn't in that would crowd out their own, drawn as one list. */
export interface Crowd {
  key: string;
  day: number;
  /** From the first class's start to the last one's end, in minutes from midnight. */
  start: number;
  end: number;
  lessons: GridLesson[];
}

export type GridItem = GridLesson | Crowd;

export const isCrowd = (item: GridItem): item is Crowd => "lessons" in item;

export const lessonsOf = (item: GridItem): GridLesson[] =>
  isCrowd(item) ? item.lessons : [item];

/** Two side by side still read well; from three on, a list does better. */
const CROWD = 3;

/** Gathers one day's classes wherever three or more meet at once, so at most two are left side by side. */
export function gatherCrowds(lessons: readonly GridLesson[]): GridItem[] {
  let groups = lessons.map((l) => ({
    start: l.start,
    end: l.end,
    lessons: [l],
  }));
  for (;;) {
    // Overlap only ever grows where something starts, so those are the times to look at
    const busiest = groups
      .map(({ start }) =>
        groups.filter((g) => g.start <= start && start < g.end),
      )
      .reduce((most, live) => (live.length > most.length ? live : most), []);
    if (busiest.length < CROWD) break;
    groups = [
      ...groups.filter((g) => !busiest.includes(g)),
      {
        start: Math.min(...busiest.map((g) => g.start)),
        end: Math.max(...busiest.map((g) => g.end)),
        lessons: busiest.flatMap((g) => g.lessons),
      },
    ];
  }
  return groups.map((group) => {
    if (group.lessons.length === 1) return group.lessons[0];
    const inOrder = group.lessons.toSorted(
      (a, b) =>
        a.start - b.start || a.end - b.end || a.key.localeCompare(b.key),
    );
    return {
      ...group,
      key: `crowd|${inOrder.map((l) => l.key).join("|")}`,
      day: inOrder[0].day,
      lessons: inOrder,
    };
  });
}

/**
 * Where each class goes in a crowd's list, in rows from its top: level with when it starts, or below
 * the one before. When they don't all fit that way they are listed from the top, as many as fit.
 */
export function crowdRows(
  { start, end, lessons }: Crowd,
  rowsPerHour: number,
): { rows: { lesson: GridLesson; top: number }[]; more: number } {
  const room = ((end - start) / 60) * rowsPerHour;
  let next = 0;
  const rows = lessons.map((lesson) => {
    const top = Math.max(next, ((lesson.start - start) / 60) * rowsPerHour);
    next = top + 1;
    return { lesson, top };
  });
  if (next <= room) return { rows, more: 0 };

  const fit = Math.floor(room);
  const shown = lessons.length <= fit ? lessons.length : Math.max(0, fit - 1);
  return {
    rows: lessons.slice(0, shown).map((lesson, top) => ({ lesson, top })),
    more: lessons.length - shown,
  };
}
