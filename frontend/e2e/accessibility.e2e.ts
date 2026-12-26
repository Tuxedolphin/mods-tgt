import AxeBuilder from "@axe-core/playwright";
import { expect, logIn, state, test } from "./support";

test("dialogs are modal, closable and start on the safe choice", async ({
  page,
}) => {
  await logIn(page);

  await page.getByRole("button", { name: "New timetable" }).click();
  const dialog = page.locator("dialog[open]");
  expect(await dialog.evaluate((d) => d.matches(":modal"))).toBe(true);
  await expect(
    dialog.getByRole("button", { name: "Close", exact: true }),
  ).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(page.locator("dialog[open]")).toHaveCount(0);

  await page.getByRole("button", { name: "Delete Spare" }).first().click();
  const confirm = page.getByRole("alertdialog");
  await expect(confirm.getByRole("button", { name: "Cancel" })).toBeFocused();
  await expect(
    confirm.getByRole("button", { name: "Delete", exact: true }),
  ).toHaveClass(/btn-error/);
  await page.keyboard.press("Escape");
});

test("the Planner tab returns to the last timetable", async ({ page }) => {
  await logIn(page);
  await expect(
    page.getByRole("link", { name: "Shared with me" }),
  ).toBeVisible();
  await expect(page.getByRole("link", { name: "Planner" })).toHaveCount(0);
  await page.goto(`/planner/${state().crowdedId}`);
  // The header is there first, but only a timetable that has opened gets a tab
  await expect(
    page.getByRole("heading", { name: "Crowded Monday" }),
  ).toBeVisible();
  await page.getByRole("link", { name: "Home" }).first().click();
  await page.getByRole("link", { name: "Planner" }).first().click();
  await expect(page).toHaveURL(new RegExp(`/planner/${state().crowdedId}$`));
  await expect(page).toHaveTitle("Crowded Monday · Mods Together");
});

const WCAG = ["wcag2a", "wcag2aa"];

for (const path of ["/login", "/register", "/forgot-password"]) {
  test(`${path} has no serious accessibility issues`, async ({ page }) => {
    await page.goto(path);
    await page.waitForLoadState("networkidle");
    const { violations } = await new AxeBuilder({ page })
      .withTags(WCAG)
      .analyze();
    expect(
      violations.filter(
        (v) => v.impact === "serious" || v.impact === "critical",
      ),
    ).toEqual([]);
  });
}

for (const path of ["/home", "/shared", "/me", "/settings", "planner"]) {
  test(`${path} has no serious accessibility issues`, async ({ page }) => {
    await logIn(page);
    await page.goto(
      path === "planner" ? `/planner/${state().crowdedId}` : path,
    );
    await page.waitForLoadState("networkidle");
    const { violations } = await new AxeBuilder({ page })
      .withTags(WCAG)
      .analyze();
    expect(
      violations.filter(
        (v) => v.impact === "serious" || v.impact === "critical",
      ),
    ).toEqual([]);
  });
}

test("a shared planner with the module search open has no serious accessibility issues", async ({
  page,
}) => {
  await logIn(page);
  await page.goto(`/planner/${state().sharedId}`);
  await page.getByRole("combobox", { name: "Add a module" }).fill("cs");
  await expect(page.getByRole("option").first()).toBeVisible();
  const { violations } = await new AxeBuilder({ page })
    .withTags(WCAG)
    .analyze();
  expect(
    violations.filter((v) => v.impact === "serious" || v.impact === "critical"),
  ).toEqual([]);
});

test("dark mode and the app's own themes keep text readable", async ({
  page,
}) => {
  await logIn(page);
  const useTheme = async (theme: string) => {
    await page.goto("/settings");
    const saved = page.waitForResponse(
      (r) =>
        r.url().endsWith("/profile/me/customisation") &&
        r.request().method() === "PUT",
    );
    const own = page.locator(`input[name="theme"][value="${theme}"]`);
    await expect(page.getByLabel("More themes")).toBeVisible();
    if ((await own.count()) > 0) await own.check();
    else await page.getByLabel("More themes").selectOption(theme);
    await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
    expect((await saved).ok()).toBe(true);
  };

  try {
    for (const theme of ["dark", "modstgt", "modstgt-night"]) {
      await useTheme(theme);
      for (const path of [
        "/home",
        "/me",
        "/support",
        `/planner/${state().crowdedId}`,
        `/planner/${state().sharedId}`,
      ]) {
        await page.goto(path);
        await page.waitForLoadState("networkidle");
        const { violations } = await new AxeBuilder({ page })
          .withRules(["color-contrast"])
          .analyze();
        expect(violations, `${theme} ${path}`).toEqual([]);
      }
    }
  } finally {
    await useTheme("winter");
  }
});
