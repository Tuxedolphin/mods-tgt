import { API_URL } from "../playwright.config";
import {
  confirmationLink,
  expect,
  logIn,
  PASSWORD,
  state,
  test,
} from "./support";

test("asks you to log in, as a notice rather than an error", async ({
  page,
}) => {
  await page.goto("/home");
  await expect(page).toHaveURL(/\/login/);
  await expect(page.getByText("Please log in to continue.")).toHaveClass(
    /text-info/,
  );
  // The message is cleared from the address; where to go back to stays
  await expect(page).toHaveURL(/\/login\?next=%2Fhome$/);
});

test("logging in from a shared link opens that timetable", async ({ page }) => {
  await page.goto(`/planner/${state().sharedId}`);
  await expect(page).toHaveURL(/\/login\?next=/);
  await page.getByLabel("Email").fill(state().owner.email);
  await page.getByLabel("Password").fill(PASSWORD);
  await page.getByLabel("Password").press("Enter");
  await expect(page).toHaveURL(new RegExp(`/planner/${state().sharedId}$`));
});

test("a shared link still opens after signing up from it", async ({ page }) => {
  await page.goto(`/planner/${state().sharedId}`);
  await expect(
    page.getByText("Log in or create an account to open that timetable."),
  ).toBeVisible();
  await page.getByRole("link", { name: "Create an account" }).click();
  await page.waitForLoadState("networkidle");

  const email = `newcomer-${Date.now()}@example.com`;
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password", { exact: true }).fill(PASSWORD);
  await page.getByLabel("Confirm password").fill(PASSWORD);
  await page.getByRole("button", { name: "Register" }).click();
  await expect(page.getByText("Thanks for registering!")).toBeVisible();

  await page.goto(await confirmationLink(email), { waitUntil: "networkidle" });
  await expect(page.getByText("Email confirmed!")).toBeVisible();
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(PASSWORD);
  await page.getByLabel("Password").press("Enter");
  await expect(page).toHaveURL(/\/welcome$/);
  await page.getByLabel("Your name").fill("Newcomer");
  await page
    .getByRole("textbox", { name: "Your handle" })
    .fill(`new${Date.now() % 1000000}`);
  await page.getByRole("button", { name: "Save and continue" }).click();
  await expect(page).toHaveURL(new RegExp(`/planner/${state().sharedId}$`));
});

test("ignores a return address that leaves the site", async ({ page }) => {
  await page.goto("/login?next=%2F%2Fevil.example");
  await page.getByLabel("Email").fill(state().owner.email);
  await page.getByLabel("Password").fill(PASSWORD);
  await page.getByLabel("Password").press("Enter");
  await expect(page).toHaveURL(/\/home$/);
});

test("keeps you signed in across reloads without storing tokens in the page", async ({
  page,
}) => {
  await logIn(page);
  await page.reload();
  await expect(page.getByRole("heading", { name: /Welcome/ })).toBeVisible();

  // The refresh token lives in an HttpOnly cookie; nothing readable by scripts holds a token
  expect(await page.evaluate(() => document.cookie)).not.toContain(
    "mt_refresh",
  );
  const stored = await page.evaluate(() => JSON.stringify({ ...localStorage }));
  expect(stored).not.toMatch(/eyJ[\w-]+\.[\w-]+/);
});

test("the account menu leads to Profile and Settings", async ({ page }) => {
  await logIn(page);
  const open = page.getByRole("button", { name: "Account menu" });
  const menu = page.getByRole("navigation", { name: "Account" });
  for (const name of ["Profile", "Settings"]) {
    await open.click();
    await menu.getByRole("link", { name }).click();
    await expect(page.getByRole("heading", { name, level: 1 })).toBeVisible();
    await expect(menu).toBeHidden();
  }

  await open.press("Enter");
  await expect(menu).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(menu).toBeHidden();
  await expect(open).toBeFocused();
});

test("logging out ends the session", async ({ page }) => {
  await logIn(page);
  await page.getByRole("button", { name: "Account menu" }).click();
  await page.getByRole("button", { name: "Log out" }).click();
  await expect(page.getByText("You have been logged out.")).toBeVisible();

  await page.goto("/home");
  await expect(page).toHaveURL(/\/login/);
});

test("wrong password says so", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("Email").fill(state().owner.email);
  await page.getByLabel("Password").fill("not-the-password");
  await page.getByRole("button", { name: "Log in" }).click();
  await expect(page.getByRole("alert").filter({ hasText: /./ })).toBeVisible();
  await expect(page).toHaveURL(/\/login/);
});

test("says the server is busy, not offline, when refresh is rate limited", async ({
  page,
}) => {
  await page.route(`${API_URL}/auth/refresh`, (route) =>
    route.fulfill({ status: 429, body: "" }),
  );
  await page.goto("/home");
  await expect(
    page.getByRole("alert").filter({ hasText: "The server is busy" }),
  ).toBeVisible();
});
