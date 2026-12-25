import AxeBuilder from "@axe-core/playwright";
import type { Page } from "@playwright/test";
import { api, apiLogIn, expect, logIn, test } from "./support";

const block = (page: Page, text: string) =>
  page.locator(`button[title*='·'][title*='${text}']`);

/** Opens a timetable of the owner's with these classes, and deletes it afterwards. */
async function withTimetable(
  page: Page,
  metaData: Record<string, unknown>[],
  act: () => Promise<void>,
) {
  const token = await apiLogIn();
  const { id } = await api<{ id: string }>(
    "/timetable",
    {
      method: "POST",
      body: JSON.stringify({
        name: "Linked classes",
        semester: 1,
        academicYear: "2026-2027",
        metaData,
      }),
    },
    token,
  );
  try {
    await logIn(page);
    await page.goto(`/planner/${id}`);
    await act();
  } finally {
    await api(`/timetable/${id}`, { method: "DELETE" }, token);
  }
}

const cs2103t = {
  moduleCode: "CS2103T",
  lessonType: "Lecture",
  lessonNo: "G01",
  colour: "bg-emerald-400",
};

const cs2100 = {
  moduleCode: "CS2100",
  lessonType: "Tutorial",
  lessonNo: "29",
  colour: "bg-sky-400",
};

test("a class that meets several times is shown, and changed, as one", async ({
  page,
}) => {
  await withTimetable(page, [cs2103t, cs2100], async () => {
    await expect(block(page, "Lecture G01")).toHaveCount(4);
    const tutorial = block(page, "Lecture G01 · Wednesday 09:00–10:00");
    await expect(tutorial).toHaveAttribute("title", /also Mon 10:00–12:00/);

    // Pointing at one meeting fades everything but the other three
    const unrelated = block(page, "Tutorial 29");
    await tutorial.hover();
    await expect(unrelated).toHaveCSS("opacity", "0.35");
    for (const meeting of await block(page, "Lecture G01").all())
      await expect(meeting).toHaveCSS("opacity", "1");

    // A class that meets once has nothing to point out
    await unrelated.hover();
    await expect(tutorial).toHaveCSS("opacity", "1");
    await expect(unrelated).toHaveCSS("opacity", "1");

    // One block for the lecture all 26 classes share, not 26
    await tutorial.click();
    // The pointer still rests on the class clicked, which mustn't fade the ones to choose from
    const choice = block(page, "Lecture G05 · Tuesday 08:00–10:00");
    await expect(choice).toBeVisible();
    await page.waitForTimeout(400);
    await expect(choice).toHaveCSS("opacity", "1");
    await page.mouse.move(0, 0);
    await expect(block(page, "LT17")).toHaveCount(1);
    const lab = block(page, "Lecture G05 · Tuesday 08:00–10:00");
    await lab.hover();
    await expect(unrelated).toHaveCSS("opacity", "0.35");
    await expect(block(page, "LT17")).toHaveCSS("opacity", "1");

    await block(page, "LT17").click();
    const chooser = page.getByRole("dialog", { name: /CS2103T lecture/ });
    await expect(chooser.getByRole("listitem")).toHaveCount(26);
    await expect(chooser.getByRole("button", { name: /^G01/ })).toBeFocused();

    const { violations } = await new AxeBuilder({ page })
      .include("[popover]")
      .analyze();
    expect(violations).toEqual([]);

    // Going straight to another block shows that one's classes instead
    await block(page, "I3-LT38").click();
    await expect(chooser).toContainText("Friday 16:00");
    await expect(chooser.getByRole("listitem")).toHaveCount(26);

    // Esc closes the list first, and only then stops choosing
    await page.keyboard.press("Escape");
    await expect(chooser).toBeHidden();
    await expect(lab).toBeVisible();

    await block(page, "LT17").click();
    await chooser
      .getByRole("button", { name: /^G05.*also Tue 08:00–10:00, Thu 12:00/ })
      .click();
    await expect(block(page, "Lecture G05")).toHaveCount(4);
    await expect(block(page, "Lecture G01")).toHaveCount(0);
  });
});

test("a module can be taught, with any number of its classes", async ({
  page,
}) => {
  await withTimetable(page, [cs2103t], async () => {
    await page.getByRole("button", { name: "I'm a TA for CS2103T" }).click();
    const taught = page.locator("button[title*='(TA)']");
    await expect(taught).toHaveCount(4);

    await taught.first().click();
    await expect(
      page
        .getByRole("status")
        .filter({ hasText: "Pick the CS2103T classes to teach" }),
    ).toBeVisible();
    await block(page, "Lecture G05 · Thursday 12:00–13:00").click();
    await expect(taught).toHaveCount(5);
    await taught
      .and(block(page, "Lecture G01 · Wednesday 09:00–10:00"))
      .click();
    await expect(taught).toHaveCount(4);
    await page.getByRole("button", { name: "Done" }).click();

    await page.reload();
    await expect(taught).toHaveCount(4);

    await page.getByRole("button", { name: "I'm a TA for CS2103T" }).click();
    await expect(taught).toHaveCount(0);
    await expect(block(page, "Lecture G01")).toHaveCount(4);

    // The classes picked come back if that was a slip
    await page.getByRole("button", { name: "Undo" }).click();
    await expect(taught).toHaveCount(4);
    await expect(
      block(page, "Lecture G05 · Thursday 12:00–13:00"),
    ).toBeVisible();
  });
});

test("two classes taught together can be dropped one at a time", async ({
  page,
}) => {
  const lecture = { ...cs2103t, isTa: true, slot: "Monday|1000|1200" };
  await withTimetable(
    page,
    [lecture, { ...lecture, lessonNo: "G05" }],
    async () => {
      const both = block(page, "Lecture G01, G05");
      await both.click();
      await both.click();
      const chooser = page.getByRole("dialog", { name: /CS2103T lecture/ });
      await chooser.getByRole("button", { name: /^G05/ }).click();
      await expect(both).toHaveCount(0);

      await block(page, "Lecture G01 · Monday 10:00").click();
      await chooser.getByRole("button", { name: /^G01/ }).click();
      await expect(
        page.getByText("This is the last CS2103T class"),
      ).toBeVisible();
      await expect(block(page, "Lecture G01 · Monday 10:00")).toHaveCount(1);
    },
  );
});

test("imports the classes someone teaches from a NUSMods link", async ({
  page,
}) => {
  await logIn(page);
  await page.goto("/home");
  await page.getByRole("button", { name: "Import from NUSMods" }).click();
  const dialog = page.getByRole("dialog", { name: "Import from NUSMods" });
  await dialog
    .getByLabel("NUSMods share link")
    .fill(
      "https://nusmods.com/timetable/sem-1/share?CS2100=TUT:(29|TUE|1000|1100|COM1-0113|3_4_5_6_7_8_9_10_11_12_13,01|THU|0900|1000|COM1-0113|3_4_5_6_7_8_9_10_11_12_13)&CS2103T=LEC:G01&ta=CS2100",
    );
  await expect(dialog.getByText("CS2100 (TA), CS2103T")).toBeVisible();
  await dialog.getByLabel("Name").fill("TA import");
  await dialog.getByRole("button", { name: "Import" }).click();

  await expect(page).toHaveURL(/\/planner\//);
  await expect(page.locator("button[title*='(TA)']")).toHaveCount(2);
  await expect(block(page, "Lecture G01")).toHaveCount(4);
  await api(
    `/timetable/${page.url().split("/").pop()}`,
    { method: "DELETE" },
    await apiLogIn(),
  );
});

test("a module without classes is listed and counted", async ({ page }) => {
  await withTimetable(page, [cs2103t], async () => {
    const mine = page.getByRole("region", { name: "Your modules" });
    await expect(mine.getByText("1 module · 4 MCs")).toBeVisible();

    await mine.getByRole("combobox").fill("CS2101");
    await mine.getByRole("option", { name: /CS2101/ }).click();
    await expect(mine.getByText("2 modules · 8 MCs")).toBeVisible();
    await expect(mine.getByText("No class times on NUSMods")).toBeVisible();
    await expect(
      mine.getByRole("button", { name: "I'm a TA for CS2101" }),
    ).toHaveCount(0);
    await expect(page.getByText(/no longer lists/)).toHaveCount(0);
    const { violations } = await new AxeBuilder({ page })
      .include("section[aria-labelledby=your-modules]")
      .withTags(["wcag2a", "wcag2aa", "wcag22aa"])
      .analyze();
    expect(violations).toEqual([]);

    // It is saved, not only shown
    await page.reload();
    await expect(mine.getByText("2 modules · 8 MCs")).toBeVisible();
  });
});

test("a module gets classes once NUSMods lists some", async ({ page }) => {
  const listedOnly = { ...cs2103t, lessonType: "", lessonNo: "" };
  await withTimetable(page, [listedOnly], async () => {
    await page.getByRole("button", { name: "Add CS2103T classes" }).click();
    await expect(block(page, "Lecture G26").first()).toBeVisible();
    await expect(
      page.getByRole("button", { name: "Add CS2103T classes" }),
    ).toHaveCount(0);
  });
});
