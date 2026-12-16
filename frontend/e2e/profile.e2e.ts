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
  await dialog.getByRole("button", { name: "Upload Image" }).click();
  await expect(page.getByText("Profile picture updated.")).toBeVisible();
  const { requestBodySize } = await (await upload).sizes();
  expect(requestBodySize).toBeGreaterThan(0);
  expect(requestBodySize).toBeLessThan(200_000);
});

test("handle checks wait for typing and explain the rule", async ({ page }) => {
  await logIn(page);
  await page.goto("/me");
  const status = page.locator("#handle-status");
  await expect(status).toHaveText("");

  await page
    .getByRole("textbox", { name: /handle/i })
    .first()
    .fill("ab");
  await expect(status).toHaveText("Handles need at least 4 characters.");
  await expect(
    page.getByRole("button", { name: "Save Changes" }),
  ).toBeDisabled();
});
