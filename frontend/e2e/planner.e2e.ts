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
  // Before Home, which loads the modules in every timetable to draw them
  await page.route("https://api.nusmods.com/**/CS2100.json", (route) =>
    route.abort(),
  );
  await logIn(page);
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

test("creates a timetable and copies another one into it", async ({ page }) => {
  await resetSpare();
  await logIn(page);
  await page.goto("/home");
  await page.getByRole("button", { name: "New timetable" }).click();
  const dialog = page.getByRole("dialog", { name: "Create a timetable" });
  await dialog.getByLabel("Name").fill("Copy target");
  await dialog.getByLabel("Academic year").selectOption("2026-2027");
  await dialog.getByLabel("Semester").selectOption("1");
  await dialog.getByRole("button", { name: "Create" }).click();
  await expect(page).toHaveURL(/\/planner\//);
  const createdId = page.url().split("/").pop()!;

  try {
    await page
      .getByRole("button", { name: "Copy from another timetable" })
      .click();
    const copy = page.getByRole("dialog", {
      name: "Copy from another timetable",
    });
    const spare = copy.locator("option", { hasText: /^Spare ·/ });
    await copy
      .getByLabel("Timetable")
      .selectOption((await spare.getAttribute("value"))!);
    await copy.getByRole("button", { name: "Copy" }).click();
    await expect(copy).toBeHidden();
    await expect(lessons(page)).toHaveCount(2);
  } finally {
    await api(
      `/timetable/${createdId}`,
      { method: "DELETE" },
      await apiLogIn(),
    );
  }
});

test("previews a NUSMods link before importing, and refuses the wrong semester", async ({
  page,
}) => {
  await logIn(page);
  await page.goto("/home");
  await page.getByRole("button", { name: "Import from NUSMods" }).click();
  const dialog = page.getByRole("dialog", { name: "Import from NUSMods" });
  const link = dialog.getByLabel("NUSMods share link");

  await link.fill("https://nusmods.link/abc");
  await expect(dialog.getByText(/Short nusmods.link links/)).toBeVisible();
  await expect(dialog.getByRole("button", { name: "Import" })).toBeDisabled();

  await link.fill(
    "https://nusmods.com/timetable/sem-1/share?CS2100=LEC:1,TUT:01&MA1521=LEC:1",
  );
  await expect(
    dialog.getByText("Found 2 modules for Semester 1: CS2100, MA1521"),
  ).toBeVisible();
  await expect(dialog.getByRole("button", { name: "Import" })).toBeEnabled();
  await dialog.getByRole("button", { name: "Cancel" }).click();
  await expect(dialog).toBeHidden();
});

test("removing a module can be undone", async ({ page }) => {
  await resetSpare();
  await logIn(page);
  await page.goto(`/planner/${state().spareId}`);
  await expect(lessons(page)).toHaveCount(2);

  await page.getByRole("button", { name: "Remove MA1521" }).click();
  await expect(lessons(page)).toHaveCount(0);
  await page
    .getByRole("region", { name: "Notifications" })
    .getByRole("button", { name: "Undo" })
    .click();
  await expect(lessons(page)).toHaveCount(2);
});

test("imports a full NUSMods link with hidden and class-less modules", async ({
  page,
}) => {
  await logIn(page);
  await page.goto("/home");
  await page.getByRole("button", { name: "Import from NUSMods" }).click();
  const dialog = page.getByRole("dialog", { name: "Import from NUSMods" });
  await dialog
    .getByLabel("NUSMods share link")
    .fill(
      "https://nusmods.com/timetable/sem-1/share?ACC1701XC=SEC:C3&BT2101=LEC:1,TUT:5&CFG1002=&CS2040=LEC:1,LAB:2A,TUT:05&GESS1025=TUT:D45&IS1128=LEC:1&IS3103=REC:G12,LEC:1&ST2334=TUT:18,LEC:1&hidden=IS3103",
    );
  await expect(dialog.getByText("Found 8 modules")).toBeVisible();
  await expect(
    dialog.getByText(/No classes in the link for CFG1002/),
  ).toBeVisible();
  await dialog.getByLabel("Name").fill("Full import");
  await dialog.getByRole("button", { name: "Import" }).click();

  await expect(page).toHaveURL(/\/planner\//);
  await expect(page.getByRole("button", { name: /^Remove / })).toHaveCount(8);
  await api(
    `/timetable/${page.url().split("/").pop()}`,
    { method: "DELETE" },
    await apiLogIn(),
  );
});

test("changing a friend's class says whose it is, and can be undone", async ({
  page,
}) => {
  await logIn(page);
  await page.goto(`/planner/${state().fitId}`);
  const theirs = page.locator(
    "button[title*='Tutorial 19'][title*='E2E friend']",
  );
  await theirs.focus();
  await page.keyboard.press("Enter");
  await expect(
    page.getByText("Choose E2E friend's new CS2100 tutorial"),
  ).toBeVisible();

  // Giving up puts the keyboard back where it was
  await page.keyboard.press("Escape");
  await expect(theirs).toBeFocused();

  await page.keyboard.press("Enter");
  const other = page.locator("button[title*='click to switch to this class']");
  await other.first().click();
  await expect(theirs).toHaveCount(0);
  const notices = page.getByRole("region", { name: "Notifications" });
  await expect(notices).toContainText("Moved E2E friend's CS2100 tutorial to");
  await notices.getByRole("button", { name: "Undo" }).click();
  await expect(theirs).toHaveCount(1);
});

test("lists clashes, and tells friends with one favourite colour apart", async ({
  page,
}) => {
  await logIn(page);
  await page.goto(`/planner/${state().crowdedId}`);
  await expect(page.getByRole("list", { name: "Clashes" })).toContainText(
    /[A-Z]+\d+[A-Z]* and [A-Z]+\d+[A-Z]*\s+clash,\s+Mon \d\d:\d\d/,
  );

  await page.goto(`/planner/${state().fitId}`);
  const blobs = page
    .getByRole("group", { name: "Show lessons for" })
    .locator("svg > path:first-child");
  await expect(blobs).toHaveCount(2);
  const [mine, theirs] = await blobs.evaluateAll((all) =>
    all.map((b) => getComputedStyle(b).fill),
  );
  expect(mine).not.toBe(theirs);
});
