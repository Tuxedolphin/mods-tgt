import { Err, Ok, type Result } from "ts-results-es";
import { slotOf } from "#lib/timetable/slots.js";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import { format_semester_name } from "#lib/utils/formatting_utils.js";

type lessonTypeAbbrev = { [lessonType: string]: string };

/** NUSMods' short names for lesson types, as used in its share links (utils/timetables/lessonId.ts). */
export const LESSON_TYPE_ABBREV: lessonTypeAbbrev = {
  "Design Lecture": "DLEC",
  Laboratory: "LAB",
  Lecture: "LEC",
  "Packaged Laboratory": "PLAB",
  "Packaged Lecture": "PLEC",
  "Packaged Tutorial": "PTUT",
  Recitation: "REC",
  "Sectional Teaching": "SEC",
  "Seminar-Style Module Class": "SEM",
  Tutorial: "TUT",
  "Tutorial Type 2": "TUT2",
  "Tutorial Type 3": "TUT3",
  Workshop: "WS",
};

const NON_MODULE_KEYS = new Set(["hidden", "ta"]);

const ABBREV_TO_LESSON_TYPE: lessonTypeAbbrev = Object.fromEntries(
  Object.entries(LESSON_TYPE_ABBREV).map(([type, abbrev]) => [abbrev, type]),
);

const DAYS: Record<string, string> = {
  MON: "Monday",
  TUE: "Tuesday",
  WED: "Wednesday",
  THU: "Thursday",
  FRI: "Friday",
  SAT: "Saturday",
  SUN: "Sunday",
};

type ParsedClass = Pick<TimetableModule, "lessonType" | "lessonNo" | "slot">;

/**
 * Reads one module's classes, or null if they are positions in NUSMods' data at the time, which
 * its links held for a while and which no longer say which class was meant.
 */
function parseClasses(serialized: string): ParsedClass[] | null {
  const classes: ParsedClass[] = [];
  // Exact meetings: LAB:(2|TUE|1600|1800|AS6-0421|3_4_5);LEC:(1|MON|1830|2030|LT15|1_2_3)
  for (const [, abbrev, meetings] of serialized.matchAll(
    /([A-Z0-9]+):\((.*?)\)(?=;|$)/g,
  )) {
    const lessonType = ABBREV_TO_LESSON_TYPE[abbrev];
    if (!lessonType || !meetings) continue;
    for (const meeting of meetings.split(",")) {
      if (/^\d+$/.test(meeting)) return null;
      const [, lessonNo, day, startTime, endTime] =
        /^(.+?)\|([A-Z]{3})\|(\d{4})\|(\d{4})\|/.exec(meeting) ?? [];
      if (!DAYS[day]) continue;
      classes.push({
        lessonType,
        lessonNo,
        slot: slotOf({ day: DAYS[day], startTime, endTime }),
      });
    }
  }
  if (serialized.includes("(")) return classes;

  // Whole classes: LAB:12,LEC:1
  for (const [, abbrev, lessonNo] of serialized.matchAll(
    /([A-Z0-9]+):([^,:]+)/g,
  )) {
    const lessonType = ABBREV_TO_LESSON_TYPE[abbrev];
    if (lessonType) classes.push({ lessonType, lessonNo });
  }
  return classes;
}

/** The modules being taught: "CS2100,CS2106", or with their classes "CS2100(TUT:2,LAB:1)" in older links. */
function parseTaModules(params: URLSearchParams): Map<string, string> {
  return new Map(
    params
      .getAll("ta")
      .flatMap((list) => [...list.matchAll(/([^,()]+)(?:\(([^)]*)\))?/g)])
      .map(([, code, classes]) => [code, classes ?? ""]),
  );
}

/** Keeps the first of each, by what `key` gives. */
function distinctBy<T>(items: readonly T[], key: (item: T) => string): T[] {
  const seen = new Set<string>();
  return items.filter((item) => {
    const k = key(item);
    return !seen.has(k) && seen.add(k);
  });
}

interface ParsedLink {
  semester_no: number;
  mods_info: TimetableModule[];
  without_classes: string[];
  outdated: string[];
}

export function parse_mods_link(
  link: string,
  user_favourite_colour: string,
): Result<ParsedLink, string> {
  const url = URL.parse(link);

  if (!url || !/^https?:$/.test(url.protocol)) {
    return Err(
      "That isn't a link. On NUSMods, open your timetable, press Share/Sync and copy the link.",
    );
  }
  if (url.hostname === "nusmods.link") {
    return Err(
      "Short nusmods.link links can't be read. Open it, then copy the full nusmods.com address from your browser.",
    );
  }
  if (!url.hostname.endsWith("nusmods.com")) {
    return Err("That isn't a NUSMods link.");
  }

  // Look for sem- / st-
  const sem = url.pathname
    .split("/")
    .find((x) => x.startsWith("sem") || x.startsWith("st"));
  if (!sem) return Err("The link doesn't say which semester it's for.");
  const semester = parse_sem_string(sem);
  if (semester.isErr()) return Err(semester.error);

  const taught = parseTaModules(url.searchParams);
  // A module may be repeated, with some of its classes each time
  const serialized = new Map<string, string[]>();
  for (const [code, classes] of url.searchParams) {
    if (NON_MODULE_KEYS.has(code)) continue;
    serialized.set(code, [...(serialized.get(code) ?? []), classes]);
  }
  for (const [code, classes] of taught) {
    if (classes) serialized.set(code, [classes]);
  }

  const result: ParsedLink = {
    semester_no: semester.value,
    mods_info: [],
    without_classes: [],
    outdated: [],
  };
  for (const [moduleCode, parts] of serialized) {
    const parsed = parts.map(parseClasses);
    if (parsed.includes(null)) {
      result.outdated.push(moduleCode);
      continue;
    }
    const all = parsed.flatMap((classes) => classes ?? []);
    const isTa = taught.has(moduleCode);
    const classes = isTa
      ? distinctBy(all, (c) => `${c.lessonType}|${c.lessonNo}|${c.slot}`)
      : // A student takes one class of each type, and all of its meetings
        distinctBy(all, (c) => c.lessonType).map(
          ({ lessonType, lessonNo }) => ({ lessonType, lessonNo }),
        );
    if (classes.length === 0) result.without_classes.push(moduleCode);
    result.mods_info.push(
      ...classes.map((c) => ({
        ...c,
        moduleCode,
        colour: user_favourite_colour,
        ...(isTa ? { isTa } : {}),
      })),
    );
  }
  return Ok(result);
}

const UNKNOWN_SEMESTER =
  "The link is for a semester Mods Together doesn't know.";

// Takes a sem-string (i.e., sem-1, sem-2, st-i) and returns the
// semester number
function parse_sem_string(sem_string: string): Result<number, string> {
  const sem_number = sem_string.split("-");

  if (sem_number.length != 2) return Err(UNKNOWN_SEMESTER);

  if (sem_number[1] === "1") return Ok(1);
  if (sem_number[1] === "2") return Ok(2);
  if (sem_number[1] === "i") return Ok(3);
  if (sem_number[1] === "ii") return Ok(4);

  return Err(UNKNOWN_SEMESTER);
}

const distinctCodes = (modules: readonly TimetableModule[]) => [
  ...new Set(modules.map((m) => m.moduleCode)),
];

export interface ShareLinkContents {
  semester: number;
  modules: TimetableModule[];
  moduleCodes: string[];
  /** The modules being taught rather than taken. */
  taCodes: string[];
  /** Modules left out because only a fresh link says which classes they mean. */
  outdated: string[];
  /** Modules in the link that have no classes, so there is nothing to import for them. */
  withoutClasses: string[];
}

/**
 * Reads a pasted NUSMods share link for an import preview. With `semester`, a link for another
 * semester is refused: its class numbers would land in the wrong timetable.
 */
export function readShareLink(
  link: string,
  colour: string,
  semester?: number,
): Result<ShareLinkContents, string> {
  const parsed = parse_mods_link(link.trim(), colour);
  if (parsed.isErr()) return parsed;
  const { semester_no, mods_info, without_classes, outdated } = parsed.value;
  if (semester !== undefined && semester_no !== semester) {
    return Err(
      `That link is for ${format_semester_name(semester_no)}, but this timetable is for ${format_semester_name(semester)}.`,
    );
  }
  if (mods_info.length === 0) {
    if (outdated.length > 0) {
      return Err(
        "That link is in an old NUSMods format. Open it on NUSMods, press Share/Sync and copy the new link.",
      );
    }
    return Err(
      without_classes.length > 0
        ? "None of the modules in that link have classes."
        : "The link has no modules in it.",
    );
  }
  return Ok({
    semester: semester_no,
    modules: mods_info,
    moduleCodes: distinctCodes(mods_info),
    taCodes: distinctCodes(mods_info.filter((m) => m.isTa)),
    outdated,
    withoutClasses: without_classes,
  });
}
