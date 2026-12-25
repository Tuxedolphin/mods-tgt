import type { LessonInfo } from "#lib/shared/shared.svelte.js";
import type {
  Profile,
  TimetableDetailedResponse,
  TimetableModule,
} from "#lib/types/db_raw_types.js";
import type { Module, RawLesson } from "#lib/types/modules.js";
import {
  default_colour_fallback,
  module_palette,
} from "#lib/utils/formatting_utils.js";
import { hasClass, includesMeeting, slotOf } from "./slots";

export const WEEKDAYS = [
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
] as const;

export type ColourMode = "module" | "person";

/** Butter, belonging to nobody, behind a class several people share when colouring by person. */
export const SHARED_LESSON_COLOUR = "bg-together";

/** Height of one hour in the grid and its loading skeleton. */
export const HOUR_HEIGHT_REM = 4.5;

// A module code is scaled to fit its block on one line, between these sizes. The glyph width is the
// widest average across every NUSMods code in the display font; the padding is the block's border and inset
export const CODE_GLYPH_EM = 0.67;
export const CODE_MIN_PX = 8.5;
export const CODE_MAX_PX = 12;
export const BLOCK_PADDING_PX = 12;

/** Narrowest lesson column that still fits a seven-character code at the smallest size; longer codes wrap. */
export const MIN_LESSON_REM =
  (7 * CODE_GLYPH_EM * CODE_MIN_PX + BLOCK_PADDING_PX) / 16;

export interface LessonOwner {
  timetableId: string;
  profile: Profile;
  isTa: boolean;
}

/** One class that can be picked at a block's time. */
export interface ClassOption {
  classNo: string;
  venue: string;
  /**
   * When else the class meets, leaving out meetings every class at this time has. Empty when
   * teaching, as each meeting is picked on its own.
   */
  alsoAt: string;
  /** Others in the room who are in this class. */
  people: Profile[];
  /** Already on the timetable being changed. */
  selected: boolean;
}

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
  /** The classes drawn here: more than one when they are taught together. */
  classNos: string[];
  /** Everyone taking this class, in timetable order. */
  owners: LessonOwner[];
  /** The timetable a click changes: the viewer's own if they take this class. */
  timetableId: string;
  colour: string;
  /** Other classes the user could pick, shown dashed while choosing. */
  isChoice: boolean;
  /** While choosing, every class to pick from at this time. Empty when there is nothing to pick. */
  options: ClassOption[];
  /** When else this class meets, as text. */
  alsoAt: string;
}

export function toMinutes(time: string): number {
  return Number(time.slice(0, 2)) * 60 + Number(time.slice(2, 4));
}

/** Minutes from midnight as 24-hour time. */
export const clock = (minutes: number): string =>
  `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;

/**
 * One colour per module across a room, by the order modules appear so they stay stable as
 * lessons change. Built from every timetable, so hiding someone doesn't recolour the rest.
 */
export function moduleColours(
  timetables: readonly TimetableDetailedResponse[],
): Map<string, string> {
  const codes = new Set(
    timetables.flatMap((t) => t.metaData.map((m) => m.moduleCode)),
  );
  return new Map(
    [...codes].map((code, i) => [
      code,
      module_palette[i % module_palette.length],
    ]),
  );
}

/**
 * Lends another colour to anyone whose favourite is already someone else's here, so colouring by
 * person can tell them apart. Goes by timetable order, which is the same for everyone in the room.
 */
export function withDistinctColours(
  timetables: readonly TimetableDetailedResponse[],
): TimetableDetailedResponse[] {
  const colourOf = (t: TimetableDetailedResponse) =>
    t.profile.colour ?? default_colour_fallback;
  const favourites = new Set(timetables.map(colourOf));
  const spare = module_palette.filter((c) => !favourites.has(c));
  const taken = new Set<string>();
  return timetables.map((t) => {
    const favourite = colourOf(t);
    const colour = taken.has(favourite)
      ? (spare.shift() ?? favourite)
      : favourite;
    taken.add(colour);
    return { ...t, profile: { ...t.profile, colour } };
  });
}

interface BuildOptions {
  timetables: TimetableDetailedResponse[];
  modules: ReadonlyMap<string, Module>;
  semester: number;
  colourMode: ColourMode;
  /** The lesson being changed; its other classes are added as choices. */
  choice?: LessonInfo;
  /** The viewer, whose timetable a shared class edits. */
  currentUserId?: string;
  /** Room-wide module colours; defaults to those of `timetables`. */
  colours?: ReadonlyMap<string, string>;
}

/** Every lesson to draw this week. Modules whose NUSMods data is missing are skipped. */
export function buildLessons({
  timetables,
  modules,
  semester,
  colourMode,
  choice,
  currentUserId,
  colours = moduleColours(timetables),
}: BuildOptions): GridLesson[] {
  const lessons: GridLesson[] = [];
  // One block per class: people sharing a class share it, and NUSMods listing a class twice at
  // the same time (different weeks or venues) adds the venue instead of a second block. Classes
  // that meet in the same room at the same time are one lesson, so they share a block too
  const blocks = new Map<string, GridLesson>();
  const personColour = (profile: Profile) =>
    profile.colour ?? default_colour_fallback;

  const block = (
    moduleCode: string,
    lesson: RawLesson,
    profile: Profile,
  ): Omit<GridLesson, "key" | "timetableId"> => ({
    day: dayOf(lesson),
    start: toMinutes(lesson.startTime),
    end: toMinutes(lesson.endTime),
    moduleCode,
    moduleName: modules.get(moduleCode)?.title ?? "",
    lesson,
    classNos: [lesson.classNo],
    owners: [],
    colour:
      colourMode === "module"
        ? (colours.get(moduleCode) ?? module_palette[0])
        : personColour(profile),
    isChoice: false,
    options: [],
    alsoAt: "",
  });

  const add = (
    timetable: TimetableDetailedResponse,
    stored: TimetableModule,
    lesson: RawLesson,
  ) => {
    const { moduleCode } = stored;
    const classKey = `${moduleCode}|${lesson.lessonType}|${slotOf(lesson)}|${lesson.classNo}`;
    const roomKey = `${moduleCode}|${sessionKey(lesson)}`;
    const owner: LessonOwner = {
      timetableId: timetable.id,
      profile: timetable.profile,
      isTa: !!stored.isTa,
    };
    const existing = blocks.get(classKey) ?? blocks.get(roomKey);
    if (!existing) {
      const created: GridLesson = {
        ...block(moduleCode, lesson, timetable.profile),
        key: classKey,
        owners: [owner],
        timetableId: timetable.id,
      };
      if (!stored.isTa) {
        created.alsoAt = describeMeetings(
          otherMeetings(slotsOf(moduleCode), lesson),
        );
      }
      blocks.set(classKey, created);
      blocks.set(roomKey, created);
      lessons.push(created);
      return;
    }

    blocks.set(classKey, existing);
    blocks.set(roomKey, existing);
    if (!existing.lesson.venue.split(", ").includes(lesson.venue)) {
      existing.lesson = {
        ...existing.lesson,
        venue: `${existing.lesson.venue}, ${lesson.venue}`,
      };
    }
    if (!existing.classNos.includes(lesson.classNo)) {
      existing.classNos.push(lesson.classNo);
      // Each class goes on to different meetings
      existing.alsoAt = "";
    }
    if (!existing.owners.some((o) => o.timetableId === timetable.id)) {
      existing.owners.push(owner);
      if (timetable.profile.userId === currentUserId) {
        existing.timetableId = timetable.id;
      }
      if (colourMode === "person") existing.colour = SHARED_LESSON_COLOUR;
    }
  };

  const slotsOf = (moduleCode: string) =>
    semesterLessons(modules.get(moduleCode), semester);

  for (const timetable of timetables) {
    for (const stored of timetable.metaData) {
      for (const lesson of slotsOf(stored.moduleCode)) {
        if (dayOf(lesson) !== -1 && includesMeeting(stored, lesson)) {
          add(timetable, stored, lesson);
        }
      }
    }
  }

  const changing = timetables.find((t) => t.id === choice?.selectedTimetableId);
  if (!choice?.moduleCode || !changing) return lessons;

  // Classes to pick from, one block per time however many classes meet then
  const { moduleCode } = choice;
  const own = changing.metaData.filter((m) => m.moduleCode === moduleCode);
  const teaching = own.some((m) => m.isTa);
  const offered = slotsOf(moduleCode).filter(
    (l) => dayOf(l) !== -1 && (teaching || l.lessonType === choice.lessonType),
  );
  for (const [time, meetings] of Map.groupBy(
    offered,
    (l) => `${l.lessonType}|${slotOf(l)}`,
  )) {
    const options = classOptions(
      meetings,
      teaching ? [] : offered,
      (lesson) => ({
        selected: own.some((m) => includesMeeting(m, lesson)),
        people: timetables
          .filter(
            (t) =>
              t !== changing &&
              t.metaData.some(
                (m) =>
                  m.moduleCode === moduleCode && includesMeeting(m, lesson),
              ),
          )
          .map((t) => t.profile),
      }),
    );
    // Someone teaching a class can still drop it
    if (!teaching && options.every((o) => o.selected)) continue;

    const drawn = lessons.filter(
      (l) =>
        l.moduleCode === moduleCode &&
        `${l.lesson.lessonType}|${slotOf(l.lesson)}` === time &&
        l.owners.some((o) => o.timetableId === changing.id),
    );
    if (drawn.length > 0) {
      for (const lesson of drawn) lesson.options = options;
      continue;
    }
    const [{ venue, alsoAt }, ...more] = options;
    lessons.push({
      ...block(
        moduleCode,
        more.length === 0 ? { ...meetings[0], venue } : meetings[0],
        changing.profile,
      ),
      key: `choice|${changing.id}|${moduleCode}|${time}`,
      timetableId: changing.id,
      classNos: options.map((o) => o.classNo),
      isChoice: true,
      options,
      alsoAt: more.length === 0 ? alsoAt : "",
    });
  }
  return lessons;
}

const dayOf = (lesson: RawLesson) =>
  WEEKDAYS.indexOf(lesson.day as (typeof WEEKDAYS)[number]);

// NUSMods gives online classes a placeholder such as E-Learn_C, which says nothing about who meets
const isRoom = (venue: string) => venue !== "" && !venue.startsWith("E-");

/** The same for classes of one module held as one: one room, one time, the same weeks. */
export const sessionKey = (lesson: RawLesson) =>
  `${lesson.lessonType}|${slotOf(lesson)}|${
    isRoom(lesson.venue)
      ? `@${lesson.venue}|${JSON.stringify(lesson.weeks)}`
      : lesson.classNo
  }`;

/** The same class at other times. */
const otherMeetings = (lessons: readonly RawLesson[], lesson: RawLesson) =>
  lessons.filter(
    (l) =>
      l.lessonType === lesson.lessonType &&
      l.classNo === lesson.classNo &&
      slotOf(l) !== slotOf(lesson),
  );

/** "Tue 08:00–10:00, Thu 12:00–13:00", in week order and each time once. */
function describeMeetings(meetings: readonly RawLesson[]): string {
  const inOrder = meetings.toSorted(
    (a, b) => dayOf(a) - dayOf(b) || a.startTime.localeCompare(b.startTime),
  );
  return [
    ...new Set(
      inOrder.map(
        (m) =>
          `${m.day.slice(0, 3)} ${clock(toMinutes(m.startTime))}–${clock(toMinutes(m.endTime))}`,
      ),
    ),
  ].join(", ");
}

/** The classes behind meetings at one time, with what tells them apart. */
function classOptions(
  meetings: readonly RawLesson[],
  offered: readonly RawLesson[],
  describe: (lesson: RawLesson) => Pick<ClassOption, "selected" | "people">,
): ClassOption[] {
  const byClass = Map.groupBy(meetings, (m) => m.classNo);
  const others = new Map(
    [...byClass].map(([classNo, [first]]) => [
      classNo,
      otherMeetings(offered, first),
    ]),
  );
  const shared = (slot: string) =>
    others.size > 1 &&
    [...others.values()].every((list) => list.some((m) => slotOf(m) === slot));
  return [...byClass]
    .map(([classNo, same]) => ({
      classNo,
      venue: [...new Set(same.map((m) => m.venue))].join(", "),
      alsoAt: describeMeetings(
        others.get(classNo)!.filter((m) => !shared(slotOf(m))),
      ),
      ...describe(same[0]),
    }))
    .sort((a, b) =>
      a.classNo.localeCompare(b.classNo, undefined, { numeric: true }),
    );
}

/** Names a class across its meetings, to point them out together. */
export const classId = (
  moduleCode: string,
  lessonType: string,
  classNo: string,
) => `${moduleCode}|${lessonType}|${classNo}`;

/** Names a lesson in one timetable, whichever class of it is picked. */
export const lessonId = (
  timetableId: string,
  moduleCode: string,
  lessonType: string,
) => `${timetableId}|${moduleCode}|${lessonType}`;

/** Every class a block belongs to, including those it could be picked for. */
export const classIdsOf = (lesson: GridLesson): string[] =>
  [...lesson.classNos, ...lesson.options.map((o) => o.classNo)].map((no) =>
    classId(lesson.moduleCode, lesson.lesson.lessonType, no),
  );

/** Modules whose stored classes NUSMods doesn't list, or not at that time any more, so they aren't drawn. */
export function unlistedClasses(
  { metaData, semester }: TimetableDetailedResponse,
  modules: ReadonlyMap<string, Module>,
): string[] {
  const unlisted = metaData.filter((stored) => {
    const module = modules.get(stored.moduleCode);
    return (
      module &&
      hasClass(stored) &&
      !semesterLessons(module, semester).some((l) => includesMeeting(stored, l))
    );
  });
  return [
    ...new Set(
      unlisted.map((m) => `${m.moduleCode} ${m.lessonType.toLowerCase()}`),
    ),
  ];
}

export function semesterLessons(
  module: Module | undefined,
  semester: number,
): readonly RawLesson[] {
  return (
    module?.semesterData.find((s) => s.semester === semester)?.timetable ?? []
  );
}

const DEFAULT_START_HOUR = 8;
const DEFAULT_END_HOUR = 18;

/** Hours to draw: a normal school day, stretched to fit anything earlier or later. */
export function visibleHours(
  lessons: readonly Pick<GridLesson, "start" | "end">[],
): {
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

const LUNCH_START = 11 * 60;
const LUNCH_END = 14 * 60;
const MIN_LUNCH = 60;

/**
 * The longest stretch around lunch when nobody has a lesson, per day. Days without lessons are
 * left out: nobody is on campus to eat with.
 */
export function lunchesTogether(
  lessons: readonly GridLesson[],
): Map<number, { start: number; end: number }> {
  const lunches = new Map<number, { start: number; end: number }>();
  for (const day of new Set(lessons.map((l) => l.day))) {
    const busy = lessons
      .filter((l) => l.day === day)
      .sort((a, b) => a.start - b.start);
    let free = LUNCH_START;
    let best = { start: 0, end: 0 };
    for (const next of [...busy, { start: LUNCH_END, end: LUNCH_END }]) {
      const end = Math.min(next.start, LUNCH_END);
      if (end - free > best.end - best.start) best = { start: free, end };
      free = Math.max(free, next.end);
    }
    if (best.end - best.start >= MIN_LUNCH) lunches.set(day, best);
  }
  return lunches;
}

/** Monday to Friday, plus Saturday when something is on. */
export function visibleDays(
  lessons: readonly Pick<GridLesson, "day">[],
): number {
  return lessons.some((l) => l.day === 5) ? 6 : 5;
}
