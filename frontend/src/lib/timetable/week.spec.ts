import { describe, expect, it } from "vitest";
import type { TimetableDetailedResponse } from "$lib/types/db_raw_types";
import type { Module } from "$lib/types/modules";
import { buildLessons, moduleColour, visibleDays, visibleHours } from "./week";

function slot(
  lessonType: string,
  classNo: string,
  day: string,
  startTime: string,
  endTime: string,
) {
  return {
    lessonType,
    classNo,
    day,
    startTime,
    endTime,
    venue: "COM1-0208",
    weeks: [1],
    size: 40,
  };
}

const modules = new Map<string, Module>([
  [
    "CS2100",
    {
      title: "Computer Organisation",
      semesterData: [
        {
          semester: 1,
          timetable: [
            slot("Tutorial", "26", "Monday", "0800", "0900"),
            slot("Tutorial", "27", "Tuesday", "0830", "0930"),
            slot("Tutorial", "28", "Saturday", "1900", "2100"),
          ],
        },
      ],
    } as unknown as Module,
  ],
  [
    "MA1521",
    {
      title: "Calculus for Computing",
      semesterData: [
        {
          semester: 1,
          timetable: [slot("Lecture", "1", "Monday", "1000", "1200")],
        },
      ],
    } as unknown as Module,
  ],
]);

function timetable(
  id: string,
  userId: string,
  colour: string,
  metaData: [string, string, string][],
) {
  return {
    id,
    name: id,
    academicYear: "2026-2027",
    semester: 1,
    createdAt: "",
    profile: {
      userId,
      username: userId,
      handle: userId,
      avatarUrl: null,
      colour,
      defaultTheme: null,
    },
    metaData: metaData.map(([moduleCode, lessonType, lessonNo]) => ({
      moduleCode,
      lessonType,
      lessonNo,
      colour,
    })),
  } as TimetableDetailedResponse;
}

const mine = timetable("t1", "me", "bg-emerald-400", [
  ["CS2100", "Tutorial", "26"],
  ["MA1521", "Lecture", "1"],
]);
const friend = timetable("t2", "friend", "bg-red-400", [
  ["MA1521", "Lecture", "1"],
]);

describe("buildLessons", () => {
  it("draws the chosen classes with times in minutes", () => {
    const lessons = buildLessons({
      timetables: [mine],
      modules,
      semester: 1,
      colourMode: "module",
    });
    expect(lessons.map((l) => [l.moduleCode, l.day, l.start, l.end])).toEqual([
      ["CS2100", 0, 480, 540],
      ["MA1521", 0, 600, 720],
    ]);
  });

  it("colours each module differently, or every lesson by its owner", () => {
    const byModule = buildLessons({
      timetables: [mine],
      modules,
      semester: 1,
      colourMode: "module",
    });
    expect(new Set(byModule.map((l) => l.colour)).size).toBe(2);
    expect(byModule[0].colour).toBe(moduleColour(mine, "CS2100"));

    const byPerson = buildLessons({
      timetables: [mine, friend],
      modules,
      semester: 1,
      colourMode: "person",
    });
    expect(
      byPerson.filter((l) => l.owner?.userId === "friend").map((l) => l.colour),
    ).toEqual(["bg-red-400"]);
  });

  it("leaves out people who are hidden", () => {
    const lessons = buildLessons({
      timetables: [mine, friend],
      modules,
      semester: 1,
      colourMode: "person",
      hiddenUserIds: ["friend"],
    });
    expect(lessons.every((l) => l.owner?.userId === "me")).toBe(true);
  });

  it("adds the other classes of the lesson being changed as choices", () => {
    const lessons = buildLessons({
      timetables: [mine],
      modules,
      semester: 1,
      colourMode: "module",
      choice: {
        moduleCode: "CS2100",
        lessonType: "Tutorial",
        classNo: "26",
        colour: "bg-sky-400",
        selectedTimetableId: "t1",
      },
    });
    const choices = lessons.filter((l) => l.isChoice);
    expect(choices.map((l) => l.lesson.classNo)).toEqual(["27", "28"]);
    expect(new Set(lessons.map((l) => l.key)).size).toBe(lessons.length);
  });

  it("gives each lesson its own key when a class meets twice at the same time", () => {
    // NUSMods lists some classes twice at one time, e.g. for different weeks or venues
    const twice = new Map<string, Module>([
      [
        "CS2106",
        {
          title: "Introduction to Operating Systems",
          semesterData: [
            {
              semester: 1,
              timetable: [
                slot("Lecture", "1", "Wednesday", "1200", "1400"),
                slot("Lecture", "1", "Wednesday", "1200", "1400"),
              ],
            },
          ],
        } as unknown as Module,
      ],
    ]);
    const lessons = buildLessons({
      timetables: [
        timetable("t1", "me", "bg-sky-400", [["CS2106", "Lecture", "1"]]),
      ],
      modules: twice,
      semester: 1,
      colourMode: "module",
    });
    expect(lessons).toHaveLength(2);
    expect(new Set(lessons.map((l) => l.key)).size).toBe(2);
  });

  it("skips modules whose details haven't loaded", () => {
    const lessons = buildLessons({
      timetables: [mine],
      modules: new Map(),
      semester: 1,
      colourMode: "module",
    });
    expect(lessons).toEqual([]);
  });
});

describe("visible range", () => {
  it("shows a normal school day by default", () => {
    expect(visibleHours([])).toEqual({ start: 8, end: 18 });
    expect(visibleDays([])).toBe(5);
  });

  it("stretches to fit evening and Saturday lessons", () => {
    const lessons = buildLessons({
      timetables: [mine],
      modules,
      semester: 1,
      colourMode: "module",
      choice: {
        moduleCode: "CS2100",
        lessonType: "Tutorial",
        classNo: "26",
        colour: "",
        selectedTimetableId: "t1",
      },
    });
    expect(visibleHours(lessons)).toEqual({ start: 8, end: 21 });
    expect(visibleDays(lessons)).toBe(6);
  });
});
