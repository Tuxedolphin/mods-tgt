import AxeBuilder from "@axe-core/playwright";
import { expect, logIn, state, test } from "./support";

test.beforeEach(async ({ page }) => {
  await logIn(page);
  await page.goto(`/planner/${state().busyId}`);
});

test("friends' classes make way for the viewer's own", async ({ page }) => {
  const mine = page.locator("button[title*='Tutorial 33 · Tuesday']");
  const crowd = page.getByRole("button", {
    name: /^3 classes you aren't in · Tuesday/,
  });
  const theirs = page.locator("button[title*='Tutorial 09A']");
  await expect(crowd).toContainText("CS1231S");
  await expect(theirs).toHaveCount(0);
  const [own, others] = [await mine.boundingBox(), await crowd.boundingBox()];
  expect(own!.x).toBeLessThan(others!.x);
  expect(own!.width).toBeGreaterThan(others!.width);

  // Pointing at a friend's class picks its other slot out of the list it is in
  await page.locator("button[title*='Lecture G08 · Tuesday']").hover();
  const wednesday = page.getByRole("button", { name: /in · Wednesday/ });
  const row = (code: string) => wednesday.getByText(code).locator("..");
  await expect(row("MA1521")).toHaveCSS("opacity", "0.35");
  await expect(row("CS2103T")).toHaveCSS("opacity", "1");

  await crowd.click();
  const list = page.getByRole("dialog", { name: /3 classes you aren't in/ });
  await expect(list.getByRole("listitem")).toHaveCount(3);
  await expect(list).toContainText("E2E ava");
  await expect(list).toContainText("Tutorial 09A");
  const { violations } = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag22aa"])
    .analyze();
  expect(violations).toEqual([]);
  await page.keyboard.press("Escape");
  await expect(list).toBeHidden();

  await page
    .getByRole("group", { name: "Focus on" })
    .getByRole("button", { name: "Everyone" })
    .click();
  await expect(crowd).toHaveCount(0);
  await expect(theirs).toBeVisible();

  // The choice is remembered
  await page.reload();
  await expect(theirs).toBeVisible();
});

test("a class in the list can be changed, and comes out while it is", async ({
  page,
}) => {
  const crowd = page.getByRole("button", {
    name: /classes you aren't in · Tuesday/,
  });
  await crowd.focus();
  await page.keyboard.press("Enter");
  const rows = page.getByRole("dialog").locator("li button");
  await expect(rows.first()).toBeFocused();
  await page.keyboard.press("Tab");
  await expect(rows.nth(1)).toContainText("CS1231S");
  await page.keyboard.press("Enter");
  await expect(
    page.getByText("Choose E2E ava's new CS1231S tutorial"),
  ).toBeVisible();
  await expect(page.locator("button[title*='Tutorial 09A']")).toBeFocused();

  await page.keyboard.press("Escape");
  await expect(crowd).toBeFocused();
  await expect(rows).toHaveCount(0);
});

test("the list says what runs into kept time, and closes when a friend changes it", async ({
  page,
  browser,
}) => {
  await page.getByRole("button", { name: "Keep free" }).click();
  const dialog = page.getByRole("dialog", { name: "Keep time free" });
  await dialog.getByRole("button", { name: "Study session" }).click();
  await dialog.getByRole("button", { name: "Tuesday" }).click();
  await dialog.getByLabel("From").selectOption("12:00");
  await dialog.getByLabel("Until").selectOption("14:00");
  await dialog.getByRole("button", { name: "Keep free" }).click();
  await expect(dialog.getByRole("listitem")).toHaveCount(1);
  await page.keyboard.press("Escape");

  await page.getByRole("button", { name: /in · Tuesday.*runs into/ }).click();
  const list = page.getByRole("dialog", { name: /classes you aren't in/ });
  await expect(
    list.getByRole("listitem").filter({ hasText: "Runs into Study session" }),
  ).toHaveCount(1);

  const context = await browser.newContext();
  const friend = await context.newPage();
  await logIn(friend, state().friend.email);
  await friend.goto(`/planner/${state().busyId}`);
  await friend.getByRole("button", { name: "Remove IS1108" }).click();
  await expect(list).toBeHidden();
  await friend
    .getByRole("region", { name: "Notifications" })
    .getByRole("button", { name: "Undo" })
    .click();
  await expect(
    page.getByRole("button", { name: /^3 classes you aren't in · Tuesday/ }),
  ).toBeVisible();
  await expect(list).toBeHidden();
  await context.close();

  await page.getByRole("button", { name: "Keep free" }).click();
  await dialog.getByRole("button", { name: /^Stop keeping/ }).click();
  await expect(dialog.getByRole("listitem")).toHaveCount(0);
});

test("hiding yourself leaves nothing to focus on", async ({ page }) => {
  const focus = page.getByRole("group", { name: "Focus on" });
  await expect(focus).toBeVisible();
  await page
    .getByRole("group", { name: "Show lessons for" })
    .getByRole("button", { name: "You" })
    .click();
  await expect(focus).toBeHidden();
  await expect(page.locator("button[title*='Tutorial 09A']")).toBeVisible();
});
