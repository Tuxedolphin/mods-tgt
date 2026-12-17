import {
  BookOpen,
  CalendarOff,
  Clock,
  Dumbbell,
  Utensils,
} from "@lucide/svelte";
import { get } from "svelte/store";
import { currentWorkingTimetable } from "#lib/shared/shared.svelte.js";
import { roomHub } from "#lib/stores/roomHub.js";
import { notify } from "#lib/stores/toasts.js";
import type { KeptTime, KeptTimeKind } from "#lib/types/db_raw_types.js";
import { clock, WEEKDAYS, type GridLesson } from "./week";

export const KEPT_KINDS: Record<
  KeptTimeKind,
  { label: string; icon: typeof Clock }
> = {
  lunch: { label: "Lunch", icon: Utensils },
  study: { label: "Study session", icon: BookOpen },
  activity: { label: "CCA", icon: Dumbbell },
  dayOff: { label: "Day off", icon: CalendarOff },
  other: { label: "Something else", icon: Clock },
};

export const keptDay = (kept: Pick<KeptTime, "day">): number =>
  WEEKDAYS.findIndex((d) => d.toLowerCase() === kept.day);

export const keptHours = (
  kept: Pick<KeptTime, "kind" | "start" | "end">,
): string =>
  kept.kind === "dayOff"
    ? "all day"
    : `${clock(kept.start)}–${clock(kept.end)}`;

type Span = Pick<GridLesson, "day" | "start" | "end">;

/** The kept times a class runs into. */
export function overlapping<T extends Omit<KeptTime, "id" | "label">>(
  lesson: Span,
  keptTimes: readonly T[],
): T[] {
  return keptTimes.filter(
    (k) =>
      keptDay(k) === lesson.day && lesson.start < k.end && k.start < lesson.end,
  );
}

/** The hour to keep out of a longer gap: noon, or as near to it as the gap allows. */
export function lunchHour(gap: { start: number; end: number }): {
  start: number;
  end: number;
} {
  const start = Math.max(gap.start, Math.min(12 * 60, gap.end - 60));
  return { start, end: start + 60 };
}

export const keepFree = (times: Omit<KeptTime, "id">[]) =>
  roomHub.edit("AddKeptTimes", times);

export async function stopKeeping(kept: KeptTime) {
  if (!(await roomHub.edit("RemoveKeptTime", kept.id))) return;
  const { id: _, ...again } = kept;
  const roomId = get(currentWorkingTimetable).timetable_id;
  const day = WEEKDAYS[keptDay(kept)] ?? "";
  notify.info(`${kept.label} on ${day} is no longer kept free.`, {
    label: "Undo",
    run: () => {
      // The toast outlives the planner, and another timetable may be open by now
      if (get(currentWorkingTimetable).timetable_id === roomId) {
        void keepFree([again]);
      } else notify.info("Open that timetable again to change it.");
    },
  });
}
