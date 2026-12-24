export const default_colour_fallback = "bg-emerald-400";

/** Distinct colours for modules, chosen to keep dark text readable on every one. */
export const module_palette = [
  "bg-sky-400",
  "bg-orange-400",
  "bg-emerald-400",
  "bg-pink-400",
  "bg-amber-300",
  "bg-violet-400",
  "bg-lime-400",
  "bg-cyan-300",
  "bg-rose-300",
  "bg-indigo-300",
  "bg-teal-300",
  "bg-fuchsia-300",
  "bg-red-300",
  "bg-yellow-300",
  "bg-green-300",
  "bg-blue-300",
  "bg-purple-300",
  "bg-stone-300",
];

export const colours = new Set([
  "bg-red-400",
  "bg-orange-400",
  "bg-amber-300",
  "bg-yellow-200",
  "bg-lime-500",
  "bg-green-400",
  "bg-emerald-400",
  "bg-teal-400",
  "bg-cyan-400",
  "bg-sky-500",
  "bg-blue-500",
  "bg-indigo-300",
  "bg-violet-400",
  "bg-purple-400",
  "bg-fuchsia-300",
  "bg-pink-400",
  "bg-rose-300",
  "bg-slate-300",
  "bg-olive-400",
  "bg-mauve-400",
  "bg-taupe-300",
  "bg-stone-400",
  "bg-teal-200",
  "bg-red-100",
]);
/** What to call the colours whose class name repeats another's. */
const COLOUR_NAMES: Record<string, string> = {
  "bg-teal-200": "mint",
  "bg-red-100": "blush",
};
export const colourName = (backgroundClass: string): string =>
  COLOUR_NAMES[backgroundClass] ??
  backgroundClass.slice(3, backgroundClass.lastIndexOf("-"));

/** A small number from an account's id that stays the same everywhere. */
export const seedOf = (userId: string): number =>
  [...userId].reduce((h, c) => (h * 31 + c.charCodeAt(0)) >>> 0, 7);

/** The colour offered to a new account. It varies, so friends who keep it seldom match. */
export const startingColour = (userId: string): string =>
  [...colours][seedOf(userId) % colours.size];

// Returns semester numbers as "Special term 1" and "Special term 2" if 3 and 4
export function format_semester_name(number: number): string {
  let semester_name = "";
  switch (number) {
    case 1:
    case 2:
      semester_name = `Semester ${number}`;
      break;
    case 3:
    case 4:
      semester_name = `Special term ${number - 2}`;
      break;
    default:
      break;
  }

  return semester_name;
}

export function format_AY_name(ay_string: string): string {
  const year_split = ay_string.split("-");
  return `AY${year_split[0]}/${year_split[1]}`;
}

const ayName = (start: number) => `${start}-${start + 1}`;

/**
 * Sensible choices when creating a timetable: NUS years start in August, and from May students
 * plan the coming year, whose data NUSMods publishes around then. Dates are local time.
 */
export function planningDefaults(today = new Date()): {
  academicYear: string;
  semester: number;
  academicYears: string[];
} {
  const month = today.getMonth();
  const currentStart =
    month >= 7 ? today.getFullYear() : today.getFullYear() - 1;
  const lookingAhead = month >= 4 && month <= 6;
  const start = lookingAhead ? currentStart + 1 : currentStart;
  return {
    academicYear: ayName(start),
    // From December, people are planning semester 2
    semester: month === 11 || month <= 3 ? 2 : 1,
    academicYears: [ayName(start), ayName(start - 1), ayName(start - 2)],
  };
}

type Named = {
  userId?: string;
  username: string | null;
  handle: string | null;
};

/** The name to show for someone: "You" for the viewer, then their name, then their handle. */
export function displayName(
  person: Named,
  viewerId?: string,
  fallback = "Someone",
): string {
  if (viewerId && person.userId === viewerId) return "You";
  return person.username ?? person.handle ?? fallback;
}

/** The CSS colour behind a stored background class, for SVG fills. */
export function cssColour(backgroundClass: string | null): string {
  return `var(--color-${(backgroundClass ?? default_colour_fallback).slice(3)})`;
}

/** The capital letter that stands for someone in badges and avatars. */
export function initialOf(person: Named): string {
  return (person.username ?? person.handle ?? "?").charAt(0).toUpperCase();
}
