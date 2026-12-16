import { API_URL } from "../playwright.config";
import { expect, logIn, state, test } from "./support";

test("asks you to log in, as a notice rather than an error", async ({
  page,
}) => {
  await page.goto("/home");
  await expect(page).toHaveURL(/\/login/);
  await expect(page.getByText("Please log in to continue.")).toHaveClass(
    /text-info/,
  );
  await expect(page).toHaveURL(/\/login$/);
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

test("logging out ends the session", async ({ page }) => {
  await logIn(page);
  await page.getByRole("button", { name: "Account menu" }).click();
  await page.getByRole("button", { name: "Logout" }).click();
  await expect(page.getByText("You have been logged out.")).toBeVisible();

  await page.goto("/home");
  await expect(page).toHaveURL(/\/login/);
});

test("wrong password says so", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("Email").fill(state().owner.email);
  await page.getByLabel("Password").fill("not-the-password");
  await page.getByRole("button", { name: "Login" }).click();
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
