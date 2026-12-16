import { writable } from "svelte/store";
import { goto } from "$app/navigation";
import { resolve } from "$app/paths";
import { persisted } from "svelte-persisted-store";
import type {
  Profile,
  TimetableDetailedResponse,
} from "$lib/types/db_raw_types";
// First param `preferences` is the local storage key.
// Second param is the initial value.
export const currentlySelectedMods = persisted(
  "selectedMods",
  [] as TimetableDetailedResponse[],
  {
    storage: "session",
  },
);

export const timetable_list_should_be_refreshed = writable(false);

export const users_to_hide = writable([] as string[]);

/** How the planner grid is colouring lessons, so module lists can show matching swatches. */
export const grid_colour_mode = writable<"module" | "person">("module");

export const currentUserInformation = persisted("clrsnus", {
  userId: "",
  username: null,
  avatarUrl: null,
  handle: null,
  colour: null,
  defaultTheme: "winter",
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
  classNo: "",
  colour: "",
  selectedTimetableId: "",
};

export const chooseModState = writable<LessonInfo>(NO_CHOICE);

export interface LessonInfo {
  moduleCode: string;
  lessonType: string;
  classNo: string;
  colour: string;
  selectedTimetableId: string;
}

/** Forgets everything cached about the signed-in user. */
export function clearUserData() {
  currentUserInformation.reset();
  currentWorkingTimetable.reset();
  currentlySelectedMods.reset();
}

/** Forgets the user and opens the login page with a notice. */
export async function sendToLogin(message: string) {
  clearUserData();
  await goto(
    `${resolve("/login")}#info_message=${encodeURIComponent(message)}`,
  );
}
