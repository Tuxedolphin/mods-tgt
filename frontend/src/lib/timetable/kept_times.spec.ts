import { describe, expect, it, vi } from "vitest";
import type { KeptTime } from "#lib/types/db_raw_types.js";
import { keptHours, lunchHour, overlapping } from "./kept_times";

vi.mock("#lib/stores/roomHub.js", () => ({ roomHub: {} }));
vi.mock("#lib/shared/shared.svelte.js", () => ({
  currentWorkingTimetable: {},
}));

const lunch: KeptTime = {
  id: "1",
  kind: "lunch",
  label: "Lunch",
  day: "tuesday",
  start: 720,
  end: 780,
};

describe("overlapping", () => {
  it("finds kept times on the same day that a class runs into", () => {
    expect(overlapping({ day: 1, start: 690, end: 750 }, [lunch])).toEqual([
      lunch,
    ]);
  });

  it("ignores other days and classes that only touch", () => {
    expect(overlapping({ day: 0, start: 690, end: 750 }, [lunch])).toEqual([]);
    expect(overlapping({ day: 1, start: 660, end: 720 }, [lunch])).toEqual([]);
  });
});

describe("lunchHour", () => {
  it("picks noon, or the nearest hour the gap allows", () => {
    expect(lunchHour({ start: 660, end: 840 })).toEqual({
      start: 720,
      end: 780,
    });
    expect(lunchHour({ start: 660, end: 750 })).toEqual({
      start: 690,
      end: 750,
    });
    expect(lunchHour({ start: 780, end: 840 })).toEqual({
      start: 780,
      end: 840,
    });
  });
});

it("keptHours says a day off lasts all day", () => {
  expect(keptHours(lunch)).toBe("12:00–13:00");
  expect(keptHours({ kind: "dayOff", start: 0, end: 1440 })).toBe("all day");
});
