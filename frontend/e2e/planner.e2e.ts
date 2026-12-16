import * as signalR from "@microsoft/signalr";
import { API_URL } from "../playwright.config";
import { api, apiLogIn, expect, logIn, state, test } from "./support";

const lessons = (page: import("@playwright/test").Page) =>
  page.locator("button[title*='·']");

async function boxes(page: import("@playwright/test").Page) {
  return lessons(page).evaluateAll((els) =>
    els.map((el) => {
      const r = el.getBoundingClientRect();
      return {
        title: el.getAttribute("title")!,
        x: r.x,
        y: r.y,
        w: r.width,
        h: r.height,
      };
    }),
  );
}

test.describe("crowded timetable", () => {
  test.beforeEach(async ({ page }) => {
    await logIn(page);
    await page.goto(`/planner/${state().crowdedId}`);
    await expect(lessons(page)).toHaveCount(20);
  });

  test("lays out clashing lessons without overlap", async ({ page }) => {
    const placed = await boxes(page);
    for (const a of placed) {
      for (const b of placed) {
        if (a === b) continue;
        const overlap =
          a.x < b.x + b.w - 1 &&
          b.x < a.x + a.w - 1 &&
          a.y < b.y + b.h - 1 &&
          b.y < a.y + a.h - 1;
        expect(overlap, `${a.title} overlaps ${b.title}`).toBe(false);
      }
    }

    const twoHours = placed.find((b) => b.title.startsWith("CS1231S"))!;
    const oneHour = placed.find(
      (b) => b.title.includes("08:00–09:00") && b.title.startsWith("CS2100"),
    )!;
    expect(Math.abs(twoHours.h - 2 * oneHour.h)).toBeLessThan(3);
  });

  test("gives each module its own colour", async ({ page }) => {
    const colours = await lessons(page)
      .locator("> div")
      .evaluateAll((els) =>
        els.map((e) => getComputedStyle(e).backgroundColor),
      );
    expect(new Set(colours).size).toBeGreaterThanOrEqual(8);
  });

  test("offers the other classes when changing one, and Esc cancels", async ({
    page,
  }) => {
    await lessons(page)
      .filter({ hasText: "CS2100" })
      .filter({ hasText: "TUT" })
      .first()
      .click();
    await expect(
      page
        .getByRole("status")
        .filter({ hasText: "Choose a new CS2100 tutorial" }),
    ).toBeVisible();
    await expect(
      page.locator("button[title*='click to switch']").first(),
    ).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(page.locator("button[title*='click to switch']")).toHaveCount(
      0,
    );
  });
});

test("says which modules NUSMods couldn't load, and retries", async ({
  page,
}) => {
  await logIn(page);
  await page.route("https://api.nusmods.com/**/CS2100.json", (route) =>
    route.abort(),
  );
  await page.goto(`/planner/${state().crowdedId}`);
  const warning = page
    .getByRole("alert")
    .filter({ hasText: "Couldn't load CS2100" });
  await expect(warning).toBeVisible();

  await page.unroute("https://api.nusmods.com/**/CS2100.json");
  await warning.getByRole("button", { name: "Try again" }).click();
  await expect(warning).toBeHidden();
  await expect(lessons(page)).toHaveCount(20);
});

/** Resets the spare timetable to one module, MA1521 Lecture 1, which meets twice a week. */
async function resetSpare() {
  const accessToken = await apiLogIn();
  const hub = new signalR.HubConnectionBuilder()
    .withUrl(`${API_URL}/hubs/room`, { accessTokenFactory: () => accessToken })
    .build();
  await hub.start();
  await hub.invoke("CreateOrJoinRoom", state().spareId);
  await hub.invoke("UpdateTimetable", state().spareId, {
    Name: "Spare",
    MetaData: [
      {
        moduleCode: "MA1521",
        lessonType: "Lecture",
        lessonNo: "1",
        colour: "bg-emerald-400",
      },
    ],
  });
  await hub.stop();
  return accessToken as string;
}

test("edits show up live in another tab", async ({ page, context }) => {
  await resetSpare();
  await logIn(page);
  const other = await context.newPage();
  for (const tab of [page, other]) {
    await tab.goto(`/planner/${state().spareId}`);
    // Lecture 1 meets twice a week
    await expect(lessons(tab)).toHaveCount(2);
  }

  await page.getByRole("button", { name: "Remove MA1521" }).click();
  await expect(lessons(other)).toHaveCount(0);
});

test("renaming from the list keeps the modules and updates an open planner", async ({
  page,
  context,
}) => {
  const accessToken = await resetSpare();
  await logIn(page);
  const planner = await context.newPage();
  await planner.goto(`/planner/${state().spareId}`);
  await expect(lessons(planner)).toHaveCount(2);

  try {
    await page.goto("/home");
    await page.getByRole("button", { name: "Rename Spare" }).first().click();
    await page.getByLabel("New name").fill("Spare renamed");
    await page.getByRole("button", { name: "Rename", exact: true }).click();

    await expect(
      planner.getByRole("heading", { name: "Spare renamed" }),
    ).toBeVisible();
    await expect(lessons(planner)).toHaveCount(2);
    await planner.reload();
    await expect(lessons(planner)).toHaveCount(2);
  } finally {
    await api(
      `/timetable/${state().spareId}`,
      { method: "PUT", body: JSON.stringify({ name: "Spare" }) },
      accessToken,
    );
  }
});

test.describe("shared room", () => {
  test.beforeEach(async ({ page }) => {
    await logIn(page);
    await page.goto(`/planner/${state().sharedId}`);
  });

  test("draws a class two people take once, naming both", async ({ page }) => {
    // MA1521 Lecture 1 meets twice a week; both people take it
    await expect(lessons(page)).toHaveCount(2);
    await expect(lessons(page).first()).toHaveAttribute(
      "title",
      /You, E2E friend$/,
    );
  });

  test("hides and shows a person's lessons", async ({ page }) => {
    const people = page.getByRole("group", { name: "Show lessons for" });
    await people.getByRole("button", { name: "E2E friend" }).click();
    await expect(
      people.getByRole("button", { name: "E2E friend" }),
    ).toHaveAttribute("aria-pressed", "false");
    await expect(lessons(page).first()).toHaveAttribute("title", /You$/);

    await people.getByRole("button", { name: "You" }).click();
    await expect(lessons(page)).toHaveCount(0);

    await people.getByRole("button", { name: "Show everyone" }).click();
    await expect(lessons(page).first()).toHaveAttribute(
      "title",
      /You, E2E friend$/,
    );
  });

  test("lists everyone else's modules under the grid", async ({ page }) => {
    const others = page.getByRole("region", { name: "Everyone else" });
    await expect(others.getByText("E2E friend")).toBeVisible();
    await expect(others.getByText("MA1521")).toBeVisible();
  });
});

test("adds a module from the search box with the keyboard", async ({
  page,
}) => {
  await resetSpare();
  await logIn(page);
  await page.goto(`/planner/${state().spareId}`);
  await expect(lessons(page)).toHaveCount(2);

  try {
    const search = page.getByRole("combobox", { name: "Add a module" });
    await search.fill("st23");
    await expect(
      page.getByRole("option", { name: /ST2334 Probability and Statistics/ }),
    ).toBeVisible();
    await search.press("ArrowDown");
    await search.press("ArrowUp");
    await search.press("Enter");

    await expect(
      page.getByRole("button", { name: "Remove ST2334" }),
    ).toBeVisible();
    await expect(search).toHaveValue("");
    await expect(lessons(page).filter({ hasText: "ST2334" })).not.toHaveCount(
      0,
    );
  } finally {
    await resetSpare();
  }
});
