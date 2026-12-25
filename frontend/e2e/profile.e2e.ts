import { expect, logIn, test } from "./support";

test("a large photo uploads as a small square avatar", async ({ page }) => {
  await logIn(page);
  await page.goto("/me");

  const png = await page.evaluate(() => {
    const canvas = Object.assign(document.createElement("canvas"), {
      width: 5000,
      height: 3000,
    });
    const ctx = canvas.getContext("2d")!;
    ctx.fillStyle = "#38bdf8";
    ctx.fillRect(0, 0, 5000, 3000);
    return canvas.toDataURL("image/png").split(",")[1];
  });

  await page
    .getByRole("button", { name: "Change profile picture" })
    .first()
    .click();
  const dialog = page.locator("dialog[open]");
  await dialog.locator('input[type="file"]').setInputFiles({
    name: "photo.png",
    mimeType: "image/png",
    buffer: Buffer.from(png, "base64"),
  });
  const upload = page.waitForRequest(
    (r) => r.url().endsWith("/profile/avatar") && r.method() === "PUT",
  );
  await dialog.getByRole("button", { name: "Save photo" }).click();
  await expect(page.getByText("Profile picture updated.")).toBeVisible();
  await expect(page.locator("main .avatar img").first()).toBeVisible();
  const { requestBodySize } = await (await upload).sizes();
  expect(requestBodySize).toBeGreaterThan(0);
  expect(requestBodySize).toBeLessThan(200_000);
});

test("handle checks wait for typing and explain the rule", async ({ page }) => {
  await logIn(page);
  await page.goto("/me");
  const handle = page.getByRole("textbox", { name: /handle/i }).first();
  await expect(handle).toHaveAccessibleDescription("");

  await handle.fill("ab");
  await expect(handle).toHaveAccessibleDescription(
    "Handles need at least 4 characters.",
  );
  await expect(
    page.getByRole("button", { name: "Save changes" }),
  ).toBeDisabled();
});

test("the welcome page sends someone signed out to log in", async ({
  page,
}) => {
  await page.goto("/welcome");
  await expect(page).toHaveURL(/\/login\?next=%2Fwelcome/);
  await expect(page.getByText("Please log in to continue.")).toBeVisible();
  await expect(page.getByText("Couldn't load your profile")).toHaveCount(0);
});

test("the welcome form waits for the profile, which would replace what was typed", async ({
  page,
}) => {
  await logIn(page);
  let arrive = () => {};
  const held = new Promise<void>((resolve) => (arrive = resolve));
  await page.route("**/profile/me", async (route) => {
    await held;
    await route.continue();
  });
  await page.goto("/welcome");
  await expect(
    page.getByRole("status", { name: "Loading your profile" }),
  ).toBeVisible();
  await expect(page.getByLabel("Your name")).toHaveCount(0);
  arrive();
  await expect(page.getByLabel("Your name")).toHaveValue("E2E owner");
});
