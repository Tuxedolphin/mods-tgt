import { writable } from "svelte/store";
import { SYSTEM_THEME } from "#lib/theme/theme.svelte.js";
import { goto } from "$app/navigation";
import { resolve } from "$app/paths";
import { persisted } from "svelte-persisted-store";
import { forgetReturnPath } from "#lib/utils/redirect.js";
import type {
  Profile,
  TimetableDetailedResponse,
} from "#lib/types/db_raw_types.js";
// First param `preferences` is the local storage key.
// Second param is the initial value.
export const currentlySelectedMods = persisted(
  "selectedMods",
  [] as TimetableDetailedResponse[],
  {
    storage: "session",
  },
);

/** Bumped to make the timetable lists on Home and Shared with me load again. */
export const timetableListVersion = writable(0);
export const refreshTimetableLists = () =>
  timetableListVersion.update((n) => n + 1);

/** How the planner grid is colouring lessons, so module lists can show matching swatches. */
export const grid_colour_mode = writable<"module" | "person">("module");

export const currentUserInformation = persisted("clrsnus", {
  userId: "",
  username: null,
  avatarUrl: null,
  handle: null,
  colour: null,
  defaultTheme: SYSTEM_THEME,
} as Profile);

export const currentWorkingTimetable = persisted(
  "erixnus",
  {
    timetable_id: "",
  },
  {
    storage: "session",
  },
);

/** No lesson being changed. */
export const NO_CHOICE: LessonInfo = {
  moduleCode: "",
  lessonType: "",
  selectedTimetableId: "",
};

export const chooseModState = writable<LessonInfo>(NO_CHOICE);

export interface LessonInfo {
  moduleCode: string;
  lessonType: string;
  selectedTimetableId: string;
}

/** Forgets everything cached about the signed-in user. */
export function clearUserData() {
  currentUserInformation.reset();
  currentWorkingTimetable.reset();
  currentlySelectedMods.reset();
}

/** Signs out locally and opens the login page, which brings the user back here afterwards. */
export async function sendToLogin(
  message: string,
  { returnHere = true }: { returnHere?: boolean } = {},
) {
  clearUserData();
  if (!returnHere) forgetReturnPath();
  const here = window.location.pathname + window.location.search;
  const next = returnHere ? `?next=${encodeURIComponent(here)}` : "";
  await goto(
    `${resolve("/login")}${next}#info_message=${encodeURIComponent(message)}`,
  );
}
