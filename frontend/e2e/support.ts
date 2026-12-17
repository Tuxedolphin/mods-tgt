import { readFileSync } from "node:fs";
import { test as base, expect, type Page } from "@playwright/test";
import { API_URL } from "../playwright.config";

export const PASSWORD = "e2e-password-123";
export const STATE_FILE = "e2e/.data/state.json";

export interface E2EState {
  owner: { email: string; handle: string };
  /** A timetable with the 15-lesson Monday that used to tile badly. */
  crowdedId: string;
  /** An empty timetable the tests may change freely. */
  spareId: string;
  /** A public-edit room where the owner and a friend both take MA1521 Lecture 1. */
  sharedId: string;
  friend: { email: string };
  /** A public-edit room where both take CS2100 and CS2040S in different classes. */
  fitId: string;
}

export const state = (): E2EState =>
  JSON.parse(readFileSync(STATE_FILE, "utf8"));

const FIXTURES = "e2e/fixtures/nusmods";

/** Serves NUSMods data from saved files, so runs don't depend on the live API. */
async function useSavedNusmods(page: Page) {
  await page.route("https://api.nusmods.com/**", async (route) => {
    const file = new URL(route.request().url()).pathname.split("/").pop()!;
    try {
      await route.fulfill({
        json: JSON.parse(readFileSync(`${FIXTURES}/${file}`, "utf8")),
      });
    } catch {
      await route.fulfill({ status: 404, body: "Not in the e2e fixtures" });
    }
  });
}

/** Calls the backend directly, for setting up data. Throws on any non-2xx response. */
export async function api<T>(
  path: string,
  init: RequestInit = {},
  token?: string,
): Promise<T> {
  const response = await fetch(`${API_URL}${path}`, {
    ...init,
    headers: {
      "Content-Type": "application/json",
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...init.headers,
    },
  });
  if (!response.ok) {
    throw new Error(
      `${init.method ?? "GET"} ${path} failed: ${response.status} ${await response.text()}`,
    );
  }
  return (response.status === 204 ? undefined : await response.json()) as T;
}

/** Logs in through the API and returns an access token. */
export async function apiLogIn(email = state().owner.email): Promise<string> {
  const { accessToken } = await api<{ accessToken: string }>("/auth/login", {
    method: "POST",
    body: JSON.stringify({ email, password: PASSWORD }),
  });
  return accessToken;
}

export async function logIn(page: Page, email = state().owner.email) {
  // A cold dev server is slow to send the scripts, and the form needs them to log in
  await page.goto("/login", { waitUntil: "networkidle" });
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(PASSWORD);
  await page.getByLabel("Password").press("Enter");
  await expect(page).toHaveURL(/\/home$/);
}

export const test = base.extend<{ page: Page }>({
  page: async ({ page }, use) => {
    await useSavedNusmods(page);
    await use(page);
  },
});

export { expect };
