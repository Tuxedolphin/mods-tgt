import { Err, Ok, type Result } from "ts-results-es";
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

export function parse_mods_link(
  link: string,
  user_favourite_colour: string,
): Result<
  {
    semester_no: number;
    mods_info: TimetableModule[];
    without_classes: string[];
  },
  string
> {
  let sem_number = 0;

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

  const path_name = url?.pathname.split("/");

  // Look for sem- / st-?
  const sem = path_name.find((x) => x.startsWith("sem") || x.startsWith("st"));

  if (!sem) return Err("The link doesn't say which semester it's for.");

  const sem_number_result = parse_sem_string(sem);

  if (sem_number_result.isErr()) return Err(sem_number_result.error);

  sem_number = sem_number_result.value;
  // Sample:
  // https://nusmods.com/timetable/sem-1/share?CS2030S=REC:02,LAB:12A,LEC:1&CS2040S=LAB:12,LEC:1
  const timetable_modules: TimetableModule[] = [];
  const without_classes: string[] = [];

  // Sample module_classes: LAB:12,LEC:1
  for (const [module_code, module_classes] of url.searchParams) {
    // Hidden and TA modules are listed as module codes, not lessons
    if (NON_MODULE_KEYS.has(module_code)) continue;

    if (!module_classes) {
      without_classes.push(module_code);
      continue;
    }

    // TA modules use "LEC:(1,2);TUT:(3)"; keep the first class of each type
    for (const [, abbrev, lesson_no] of module_classes.matchAll(
      /([A-Z0-9]+):\(?([^,;()]+)/g,
    )) {
      const lesson_type = ABBREV_TO_LESSON_TYPE[abbrev];
      if (!lesson_type) continue;
      if (
        timetable_modules.some(
          (m) => m.moduleCode === module_code && m.lessonType === lesson_type,
        )
      )
        continue;

      timetable_modules.push({
        colour: user_favourite_colour,
        lessonNo: lesson_no,
        moduleCode: module_code,
        lessonType: lesson_type,
      });
    }
  }

  return Ok({
    mods_info: timetable_modules,
    semester_no: sem_number,
    without_classes,
  });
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

export interface ShareLinkContents {
  semester: number;
  modules: TimetableModule[];
  moduleCodes: string[];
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
  const { semester_no, mods_info, without_classes } = parsed.value;
  if (semester !== undefined && semester_no !== semester) {
    return Err(
      `That link is for ${format_semester_name(semester_no)}, but this timetable is for ${format_semester_name(semester)}.`,
    );
  }
  if (mods_info.length === 0) {
    return Err(
      without_classes.length > 0
        ? "None of the modules in that link have classes."
        : "The link has no modules in it.",
    );
  }
  return Ok({
    semester: semester_no,
    modules: mods_info,
    moduleCodes: [...new Set(mods_info.map((m) => m.moduleCode))],
    withoutClasses: without_classes,
  });
}
