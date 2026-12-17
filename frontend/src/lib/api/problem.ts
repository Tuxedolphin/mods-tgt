import { isHTTPError, isNetworkError, isTimeoutError } from "ky";
import type { ProblemDetails } from "#lib/types/db_raw_types.js";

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
