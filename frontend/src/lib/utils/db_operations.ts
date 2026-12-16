import ky, { isHTTPError, isNetworkError, isTimeoutError } from "ky";
import { Err, Ok, type Result } from "ts-results-es";
import { goto } from "$app/navigation";
import { resolve } from "$app/paths";
import { PUBLIC_DB_LINK } from "$env/static/public";
import {
  endSession,
  getAccessToken,
  refreshSession,
  startSession,
} from "$lib/auth/session";
import {
  clearUserData,
  currentUserInformation,
} from "$lib/shared/shared.svelte";
import type {
  AuthResponse,
  HandleAvailabilityResponse,
  ProblemDetails,
  Profile,
  RegisterResponse,
  SharedTimetableSummaryResponse,
  TimetablePostTemplate,
  TimetableResponse,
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

async function sendToLogin(message: string) {
  clearUserData();
  await goto(
    `${resolve("/login")}#error_description=${encodeURIComponent(message)}`,
  );
}

/** A message for the user, preferring what the API said over the generic fallback. */
export function problemMessage(error: unknown, fallback: string): string {
  if (isHTTPError(error)) {
    const problem = (error.data ?? {}) as ProblemDetails;
    const fieldError = Object.values(problem.errors ?? {}).flat()[0];
    if (fieldError) return fieldError;
    if (error.response.status === 429) {
      return "Too many attempts. Please wait a minute and try again.";
    }
    if (problem.title && error.response.status < 500) return problem.title;
    return fallback;
  }
  if (isNetworkError(error) || isTimeoutError(error)) {
    return "Can't reach the server. Check your connection and try again.";
  }
  return fallback;
}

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

export function get_timetable_by_id(
  timetable_id: string,
): Promise<Result<TimetableResponse, string>> {
  return attempt(
    () => api.get(`timetable/${timetable_id}`).json<TimetableResponse>(),
    "Couldn't load the timetable.",
  );
}

export function create_empty_timetable(
  name: string,
  semester: number,
  academic_year: string,
): Promise<Result<TimetableSummaryResponse, string>> {
  const json: TimetablePostTemplate = {
    academicYear: academic_year,
    metaData: [],
    name,
    semester,
  };
  return attempt(
    () => api.post("timetable", { json }).json<TimetableSummaryResponse>(),
    "Couldn't create the timetable.",
  );
}

export function put_timetable_by_id(
  timetable_id: string,
  timetable: TimetableResponse,
) {
  return attempt(
    () => api.put(`timetable/${timetable_id}`, { json: timetable }),
    "Couldn't save the timetable.",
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
