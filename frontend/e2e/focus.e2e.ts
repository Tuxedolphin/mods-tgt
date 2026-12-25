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
});

test("a class in the list can be changed, and comes out while it is", async ({
  page,
}) => {
  const crowd = page.getByRole("button", {
    name: /classes you aren't in · Tuesday/,
  });
  await crowd.focus();
  await page.keyboard.press("Enter");
  await page
    .getByRole("dialog")
    .getByRole("button", { name: /CS1231S/ })
    .press("Enter");
  await expect(
    page.getByText("Choose E2E ava's new CS1231S tutorial"),
  ).toBeVisible();
  await expect(page.locator("button[title*='Tutorial 09A']")).toBeVisible();

  await page.keyboard.press("Escape");
  await expect(crowd).toBeFocused();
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
