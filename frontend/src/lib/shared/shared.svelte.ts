import { writable } from "svelte/store";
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

export const is_logging_out = writable(false);

export const timetable_list_should_be_refreshed = writable(false);

export const users_to_hide = writable([] as string[]);

interface AccessTokenInfo {
  a: string; // Access Token
  b: boolean; // Guest Login
}

export const token_information = persisted("xhnus", {
  a: "",
  b: false,
} as AccessTokenInfo);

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

export const chooseModState = writable({
  moduleCode: "",
  lessonType: "",
  classNo: "",
  colour: "",
  selectedTimetableId: "",
} as LessonInfo);

export interface LessonInfo {
  moduleCode: string;
  lessonType: string;
  classNo: string;
  colour: string;
  selectedTimetableId: string;
}

export function clearSession() {
  token_information.reset();
  currentUserInformation.reset();
  currentWorkingTimetable.reset();
  currentlySelectedMods.reset();
}
