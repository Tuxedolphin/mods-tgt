import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { RawLesson } from "#lib/types/modules.js";

/** Names one weekly meeting of a class. The backend compares these too (TimetableModule.Slot). */
export const slotOf = ({
  day,
  startTime,
  endTime,
}: Pick<RawLesson, "day" | "startTime" | "endTime">): string =>
  `${day}|${startTime}|${endTime}`;

/** Whether a stored class includes this meeting. */
export const includesMeeting = (
  stored: Pick<TimetableModule, "lessonType" | "lessonNo" | "slot">,
  lesson: RawLesson,
): boolean =>
  stored.lessonType === lesson.lessonType &&
  stored.lessonNo === lesson.classNo &&
  (!stored.slot || stored.slot === slotOf(lesson));
