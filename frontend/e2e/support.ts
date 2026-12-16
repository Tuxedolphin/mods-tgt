import { readFileSync } from "node:fs";
import { test as base, expect, type Page } from "@playwright/test";

export const PASSWORD = "e2e-password-123";
export const STATE_FILE = "e2e/.data/state.json";

export interface E2EState {
  owner: { email: string; handle: string };
  /** A timetable with the 15-lesson Monday that used to tile badly. */
  crowdedId: string;
  /** An empty timetable the tests may change freely. */
  spareId: string;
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

export async function logIn(page: Page, email = state().owner.email) {
  await page.goto("/login");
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
