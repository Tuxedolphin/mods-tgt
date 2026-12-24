export type RoomRole = "owner" | "editor" | "viewer";
export type RoomVisibility = "publicView" | "publicEdit" | "restricted";

export interface AuthResponse {
  accessToken: string;
  expiresIn: number;
  tokenType: string;
}

export interface HandleAvailabilityResponse {
  available: boolean;
  reason:
    null | "taken" | "reserved" | "invalidFormat" | "tooShort" | "tooLong";
}

export interface Profile {
  userId: string;
  username: string | null;
  avatarUrl: string | null;
  handle: string | null;
  colour: string | null;
  defaultTheme: string | null | undefined;
}

export interface RoomProfile extends Profile {
  role: RoomRole;
  isInRoom: boolean;
}

export interface RegisterResponse {
  message: string;
}

/** RFC 9457 problem details as the API returns them; `errors` only on validation failures. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  errorCode?: string;
  errors?: Record<string, string[]>;
}

export interface TimetableSummaryResponse {
  id: string;
  name: string;
  semester: number;
  academicYear: string;
  createdAt: string;
}

/** A main timetable in a list, with everyone's classes in it: the main one first. */
export interface TimetableOverviewResponse extends TimetableSummaryResponse {
  profile: Profile;
  timetables: TimetableDetailedResponse[];
}

export interface TimetableResponse extends TimetableSummaryResponse {
  metaData: TimetableModule[];
}

export interface RoomInformation {
  roomId: string;
  members: RoomProfile[];
  timetables: TimetableDetailedResponse[];
  visibility: RoomVisibility;
  keptTimes: KeptTime[];
}

export type WeekDay =
  | "monday"
  | "tuesday"
  | "wednesday"
  | "thursday"
  | "friday"
  | "saturday"
  | "sunday";

export type KeptTimeKind = "lunch" | "study" | "activity" | "dayOff" | "other";

/** Time the whole room wants free of classes; `start` and `end` are minutes from midnight. */
export interface KeptTime {
  id: string;
  kind: KeptTimeKind;
  label: string;
  day: WeekDay;
  start: number;
  end: number;
}

export interface LessonKey {
  moduleCode: string;
  lessonType: string;
}

/** What someone wants from a better-fitting timetable; times are minutes from midnight. */
export interface FitPreferences {
  earliestStart: number | null;
  latestEnd: number | null;
  daysOff: WeekDay[];
  lunchBreak: boolean;
  compactDays: boolean;
  fewerCampusDays: boolean;
  maxConsecutiveHours: number | null;
  pinned: LessonKey[];
  /** Classes someone skips or watches later, which the search ignores. */
  recorded: LessonKey[];
}

export type SolveScope = "me" | "everyone";
export type SolveFocus = "balanced" | "together";

export interface LessonChange extends LessonKey {
  userId: string;
  timetableId: string;
  from: string;
  to: string;
}

export interface SolutionIssue extends LessonKey {
  kind: "clash" | "keptTime" | "dayOff" | "tooEarly" | "tooLate";
  userId: string;
  detail: string | null;
}

export interface SolveResponse {
  scope: SolveScope;
  requestedBy: string;
  createdAt: string;
  sharedBefore: number;
  solutions: {
    sharedClasses: (LessonKey & { classNo: string; userIds: string[] })[];
    changes: LessonChange[];
    issues: SolutionIssue[];
  }[];
  skipped: (LessonKey & { userId: string })[];
  withoutPreferences: string[];
  /** What it was worked out from; see `isOutdated`. */
  basedOn: {
    timetables: Record<
      string,
      (LessonKey & { classNo: string; slot?: string | null })[]
    >;
    keptTimes: string[];
  };
}

export interface TimetableDetailedResponse extends TimetableResponse {
  profile: Profile;
}

export interface TimetableModule {
  moduleCode: string;
  lessonNo: string;
  lessonType: string;
  colour: string;
  /** Set when teaching the module: any number of its classes, and none has to be taken. */
  isTa?: boolean | null;
  /** The one weekly meeting of the class that is taught, as made by `slotOf`; absent for all of them. */
  slot?: string | null;
}

export interface TimetablePostTemplate {
  name: string;
  semester: number;
  academicYear: string;
  metaData: TimetableModule[];
}
