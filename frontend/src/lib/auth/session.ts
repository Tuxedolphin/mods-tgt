import ky, { isHTTPError } from "ky";
import { writable } from "svelte/store";
import { PUBLIC_DB_LINK } from "$env/static/public";

export interface AuthTokens {
  accessToken: string;
  expiresIn: number;
}

export type SessionState = "unknown" | "signed-in" | "signed-out";

/**
 * The access token lives only in memory, so a page load starts as "unknown" until
 * {@link restoreSession} has exchanged the HttpOnly refresh cookie for a new one.
 */
export const session = writable<SessionState>("unknown");

// Refresh slightly early so a request never leaves with a token that expires in transit
const EXPIRY_MARGIN_MS = 60_000;
const LEGACY_TOKEN_KEY = "xhnus";

let accessToken: string | null = null;
let expiresAt = 0;
let inFlight: Promise<string | null> | null = null;

export function startSession(tokens: AuthTokens) {
  accessToken = tokens.accessToken;
  expiresAt = Date.now() + tokens.expiresIn * 1000;
  session.set("signed-in");
}

export function endSession() {
  accessToken = null;
  expiresAt = 0;
  session.set("signed-out");
}

/** A usable access token, refreshing first if it is missing or about to expire. */
export async function getAccessToken(): Promise<string | null> {
  if (accessToken && Date.now() < expiresAt - EXPIRY_MARGIN_MS) {
    return accessToken;
  }
  return refreshSession();
}

/**
 * Restores the session after a page load. Resolves to false when the user has to log in, and
 * rejects when the server can't be reached, so callers don't log people out for being offline.
 */
export async function restoreSession(): Promise<boolean> {
  // Tokens used to be kept in localStorage; drop any left behind by older versions
  localStorage.removeItem(LEGACY_TOKEN_KEY);
  return (await getAccessToken()) !== null;
}

/**
 * Exchanges the refresh cookie for a new access token. Calls in the same tab share one request,
 * and tabs take turns through a Web Lock: each refresh rotates the cookie, so a tab that waited
 * sends the cookie the previous tab just received instead of the one that was revoked.
 */
export function refreshSession(): Promise<string | null> {
  inFlight ??= withRefreshLock(requestNewToken).finally(() => {
    inFlight = null;
  });
  return inFlight;
}

function withRefreshLock<T>(task: () => Promise<T>): Promise<T> {
  return "locks" in navigator
    ? navigator.locks.request("mods-tgt-refresh", task)
    : task();
}

async function requestNewToken(): Promise<string | null> {
  try {
    const tokens = await ky
      .post("auth/refresh", {
        baseUrl: PUBLIC_DB_LINK,
        credentials: "include",
        retry: 0,
      })
      .json<AuthTokens>();
    startSession(tokens);
    return tokens.accessToken;
  } catch (error) {
    if (isHTTPError(error) && error.response.status === 401) {
      endSession();
      return null;
    }
    throw error;
  }
}
