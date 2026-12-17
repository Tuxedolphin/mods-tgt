import ky from "ky";
import { Err, Ok, type Result } from "ts-results-es";
import { PUBLIC_DB_LINK } from "$app/env/public";
import { problemMessage } from "#lib/api/problem.js";
import {
  endSession,
  getAccessToken,
  refreshSession,
  startSession,
} from "#lib/auth/session.js";
import {
  sendToLogin,
  currentUserInformation,
} from "#lib/shared/shared.svelte.js";
import type {
  AuthResponse,
  FitPreferences,
  HandleAvailabilityResponse,
  Profile,
  RegisterResponse,
  SharedTimetableSummaryResponse,
  SolveFocus,
  SolveResponse,
  SolveScope,
  TimetablePostTemplate,
  TimetableSummaryResponse,
} from "../types/db_raw_types";

// Auth endpoints answer 401 for wrong passwords, so they skip the refresh-and-retry handling
const publicApi = ky.create({
  baseUrl: PUBLIC_DB_LINK,
  credentials: "include",
});

const api = publicApi.extend({
  hooks: {
    beforeRequest: [
      async ({ request }) => {
        const token = await getAccessToken();
        if (token) {
          request.headers.set("Authorization", `Bearer ${token}`);
        }
      },
    ],
    afterResponse: [
      async ({ request, response, retryCount }) => {
        if (response.status !== 401 || retryCount > 0) {
          return;
        }

        const token = await refreshSession();
        if (!token) {
          await sendToLogin("Your session has expired. Please log in again.");
          return;
        }

        const headers = new Headers(request.headers);
        headers.set("Authorization", `Bearer ${token}`);
        return ky.retry({ request: new Request(request, { headers }) });
      },
    ],
  },
});

async function attempt<T>(
  request: () => Promise<T>,
  fallback: string,
): Promise<Result<T, string>> {
  try {
    return Ok(await request());
  } catch (error) {
    return Err(problemMessage(error, fallback));
  }
}

export function register_db(email: string, password: string) {
  return attempt(
    () =>
      publicApi
        .post("auth/register", { json: { email, password } })
        .json<RegisterResponse>(),
    "Couldn't register. Please try again.",
  );
}

export async function login_to_db(
  email: string,
  password: string,
): Promise<Result<AuthResponse, string>> {
  const result = await attempt(
    () =>
      publicApi
        .post("auth/login", { json: { email, password } })
        .json<AuthResponse>(),
    "Couldn't log in. Please try again.",
  );
  if (result.isOk()) startSession(result.value);
  return result;
}

export async function logout_db(): Promise<void> {
  try {
    await api.post("auth/logout");
  } catch {
    // An expired session is already logged out on the server
  }
  endSession();
}

export function forgot_password(email: string) {
  return attempt(
    () => publicApi.post("auth/forgot-password", { json: { email } }),
    "Couldn't send the email. Please try again.",
  );
}

export function reset_password(token_hash: string, password: string) {
  return attempt(
    () =>
      publicApi.post("auth/reset-password", {
        json: { tokenHash: token_hash, password },
      }),
    "Couldn't reset the password. Please try again.",
  );
}

export function update_user_password(
  old_password: string,
  new_password: string,
) {
  return attempt(
    () =>
      api.post("auth/update-password", {
        json: { oldPassword: old_password, newPassword: new_password },
      }),
    "Couldn't update the password. Please try again.",
  );
}

export async function get_user_info(): Promise<Result<Profile, string>> {
  const result = await attempt(
    () => api.get("profile/me").json<Profile>(),
    "Couldn't load your profile.",
  );
  if (result.isOk()) currentUserInformation.set(result.value);
  return result;
}

export function check_handle(
  handle: string,
): Promise<Result<HandleAvailabilityResponse, string>> {
  if (handle === "") {
    return Promise.resolve(Err("Handle not provided"));
  }
  return attempt(
    () =>
      api
        .get("profile/check-handle", { searchParams: { handle } })
        .json<HandleAvailabilityResponse>(),
    "Couldn't check the handle. Please try again.",
  );
}

export function update_user_profile(profile: Profile) {
  return attempt(
    () => api.put("profile/me", { json: profile }),
    "Couldn't update your profile. Please try again.",
  );
}

export function update_user_preferences(profile: Profile) {
  return attempt(
    () => api.put("profile/me/customisation", { json: profile }),
    "Couldn't update your preferences. Please try again.",
  );
}

/**
 * Saves the name and handle, then the colour and theme, and refreshes the cached profile either
 * way. The first part failing is an error; a failed second part comes back as `preferencesError`,
 * since the account is usable without it.
 */
export async function save_profile(
  profile: Profile,
): Promise<Result<{ preferencesError?: string }, string>> {
  const saved = await update_user_profile(profile);
  if (saved.isErr()) return saved;
  const preferences = await update_user_preferences(profile);
  await get_user_info();
  return Ok({
    preferencesError: preferences.isErr() ? preferences.error : undefined,
  });
}

export function update_user_profile_photo(image: Blob) {
  const body = new FormData();
  body.append("file", image);
  return attempt(
    () => api.put("profile/avatar", { body }),
    "Couldn't change the picture. Please try again.",
  );
}

export function delete_user_profile_photo() {
  return attempt(
    () => api.delete("profile/avatar"),
    "Couldn't remove the picture. Please try again.",
  );
}

export async function delete_user() {
  const result = await attempt(
    () => api.delete("profile/me"),
    "Couldn't delete the account. Please try again.",
  );
  if (result.isOk()) endSession();
  return result;
}

export function get_timetables(): Promise<
  Result<TimetableSummaryResponse[], string>
> {
  return attempt(
    () => api.get("timetable").json<TimetableSummaryResponse[]>(),
    "Couldn't load your timetables.",
  );
}

export function get_shared_timetables(): Promise<
  Result<SharedTimetableSummaryResponse[], string>
> {
  return attempt(
    () => api.get("timetable/shared").json<SharedTimetableSummaryResponse[]>(),
    "Couldn't load shared timetables.",
  );
}

/** Creates a timetable, with its modules if given, in one request. */
export function create_timetable(
  json: TimetablePostTemplate,
): Promise<Result<TimetableSummaryResponse, string>> {
  return attempt(
    () => api.post("timetable", { json }).json<TimetableSummaryResponse>(),
    "Couldn't create the timetable.",
  );
}

export function rename_tt_by_id(timetable_id: string, name: string) {
  return attempt(
    () => api.put(`timetable/${timetable_id}`, { json: { name } }),
    "Couldn't rename the timetable.",
  );
}

export function delete_timetable_by_id(timetable_id: string) {
  return attempt(
    () => api.delete(`timetable/${timetable_id}`),
    "Couldn't delete the timetable.",
  );
}

/** The user's own preferences for a room, or null if they never set any. */
export function get_fit_preferences(
  room_id: string,
): Promise<Result<FitPreferences | null, string>> {
  return attempt(async () => {
    const response = await api.get(`optimiser/room/${room_id}/preferences`);
    return response.status === 204
      ? null
      : await response.json<FitPreferences>();
  }, "Couldn't load your preferences.");
}

export function save_fit_preferences(room_id: string, json: FitPreferences) {
  return attempt(
    () => api.put(`optimiser/room/${room_id}/preferences`, { json }),
    "Couldn't save your preferences. Please try again.",
  );
}

export function solve_better_fit(
  room_id: string,
  json: { scope: SolveScope; focus: SolveFocus },
  signal: AbortSignal,
): Promise<Result<SolveResponse, string>> {
  return attempt(
    () =>
      // It may have to wait its turn behind someone else's search
      api
        .post(`optimiser/room/${room_id}/solve`, {
          json,
          signal,
          timeout: 60_000,
        })
        .json<SolveResponse>(),
    "Couldn't find a better fit just now. Please try again.",
  );
}

/** The latest suggestion anyone made for everyone in the room. */
export function get_better_fit(
  room_id: string,
): Promise<Result<SolveResponse, string>> {
  return attempt(
    () => api.get(`optimiser/room/${room_id}/result`).json<SolveResponse>(),
    "Couldn't load the suggestion.",
  );
}
