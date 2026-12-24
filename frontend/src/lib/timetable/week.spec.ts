import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import type { TimetableDetailedResponse } from "#lib/types/db_raw_types.js";
import type { Module } from "#lib/types/modules.js";
import {
  buildLessons,
  classIdsOf,
  type GridLesson,
  lunchesTogether,
  moduleColours,
  unlistedClasses,
  SHARED_LESSON_COLOUR,
  visibleDays,
  visibleHours,
  withDistinctColours,
} from "./week";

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
    expect(byModule[0].colour).toBe(moduleColours([mine]).get("CS2100"));

    const byPerson = buildLessons({
      timetables: [mine, friend],
      modules,
      semester: 1,
      colourMode: "person",
    });
    expect(byPerson.map((l) => [l.moduleCode, l.colour])).toEqual([
      ["CS2100", "bg-emerald-400"],
      ["MA1521", SHARED_LESSON_COLOUR],
    ]);
  });

  it("draws a class several people take once, listing everyone", () => {
    const lessons = buildLessons({
      timetables: [friend, mine],
      modules,
      semester: 1,
      colourMode: "module",
      currentUserId: "me",
    });
    const shared = lessons.filter((l) => l.moduleCode === "MA1521");
    expect(shared).toHaveLength(1);
    expect(shared[0].owners.map((o) => o.profile.userId)).toEqual([
      "friend",
      "me",
    ]);
    // Clicking it changes the viewer's own copy
    expect(shared[0].timetableId).toBe("t1");
  });

  it("keeps different classes of a module at the same time apart", () => {
    const otherClass = timetable("t3", "other", "bg-sky-400", [
      ["CS2100", "Tutorial", "27"],
    ]);
    const lessons = buildLessons({
      timetables: [mine, otherClass],
      modules,
      semester: 1,
      colourMode: "person",
    });
    expect(lessons.filter((l) => l.moduleCode === "CS2100")).toHaveLength(2);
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
        selectedTimetableId: "t1",
      },
    });
    const choices = lessons.filter((l) => l.isChoice);
    expect(choices.map((l) => l.lesson.classNo)).toEqual(["27", "28"]);
    expect(new Set(lessons.map((l) => l.key)).size).toBe(lessons.length);
  });

  it("draws a class listed twice at the same time once, with both venues", () => {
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
                {
                  ...slot("Lecture", "1", "Wednesday", "1200", "1400"),
                  venue: "LT19",
                },
                {
                  ...slot("Lecture", "1", "Wednesday", "1200", "1400"),
                  venue: "LT27",
                },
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
    expect(lessons).toHaveLength(1);
    expect(lessons[0].lesson.venue).toBe("LT19, LT27");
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
        selectedTimetableId: "t1",
      },
    });
    expect(visibleHours(lessons)).toEqual({ start: 8, end: 21 });
    expect(visibleDays(lessons)).toBe(6);
  });
});

describe("moduleColours", () => {
  it("gives a module the same colour in everyone's timetable", () => {
    const colours = moduleColours([mine, friend]);
    expect([...colours.keys()]).toEqual(["CS2100", "MA1521"]);
    expect(colours.get("CS2100")).not.toBe(colours.get("MA1521"));
  });
});

describe("lunchesTogether", () => {
  const busy = (...slots: [day: number, start: number, end: number][]) =>
    slots.map(([day, start, end]) => ({
      day,
      start: start * 60,
      end: end * 60,
    })) as GridLesson[];

  it("finds the longest gap around lunch", () => {
    const lunches = lunchesTogether(
      busy([0, 9, 11.5], [0, 12, 13], [1, 9, 12]),
    );
    expect(lunches.get(0)).toEqual({ start: 13 * 60, end: 14 * 60 });
    expect(lunches.get(1)).toEqual({ start: 12 * 60, end: 14 * 60 });
  });

  it("ignores gaps under an hour, overlapping lessons and days off", () => {
    const lunches = lunchesTogether(
      busy([0, 10, 13.5], [0, 11, 12], [2, 11, 14]),
    );
    expect([...lunches.keys()]).toEqual([]);
  });

  it("offers the whole window when lessons are only early or late", () => {
    const lunches = lunchesTogether(busy([3, 8, 10], [3, 15, 17]));
    expect(lunches.get(3)).toEqual({ start: 11 * 60, end: 14 * 60 });
  });
});

// Each CS2103T class has two meetings of its own and two that all of them share
describe("classes that meet several times a week", () => {
  const cs2103t = JSON.parse(
    readFileSync("e2e/fixtures/nusmods/CS2103T.json", "utf8"),
  ) as Module;
  const build = (timetables: TimetableDetailedResponse[], choosing?: string) =>
    buildLessons({
      timetables,
      modules: new Map([["CS2103T", cs2103t]]),
      semester: 1,
      colourMode: "module",
      choice:
        choosing === undefined
          ? undefined
          : {
              moduleCode: "CS2103T",
              lessonType: "Lecture",
              selectedTimetableId: choosing,
            },
    });
  const g01 = timetable("t1", "me", "bg-x", [["CS2103T", "Lecture", "G01"]]);
  const g05 = timetable("t2", "friend", "bg-y", [
    ["CS2103T", "Lecture", "G05"],
  ]);
  const at = (lessons: GridLesson[], day: number, hour: number) =>
    lessons.filter((l) => l.day === day && l.start === hour * 60);

  it("says when else the class meets", () => {
    expect(at(build([g01]), 2, 9)[0].alsoAt).toBe(
      "Mon 10:00–12:00, Mon 14:00–16:00, Fri 16:00–18:00",
    );
  });

  it("draws a lecture two classes share once", () => {
    const lessons = build([g01, g05]);
    expect(lessons).toHaveLength(6);
    const [lecture] = at(lessons, 0, 10);
    expect(lecture.classNos).toEqual(["G01", "G05"]);
    expect(lecture.owners).toHaveLength(2);
  });

  it("offers one block per time, not one per class", () => {
    const lessons = build([g01, g05], "t1");
    const times = lessons
      .filter((l) => l.isChoice)
      .map((l) => `${l.day}|${l.start}|${l.end}`);
    expect(new Set(times).size).toBe(times.length);

    // The shared lecture stays one block, and lists every class by what differs
    const [lecture, ...more] = at(lessons, 0, 10);
    expect(more).toEqual([]);
    expect(lecture.options).toHaveLength(26);
    const option = lecture.options.find((o) => o.classNo === "G05")!;
    expect(option.alsoAt).toBe("Tue 08:00–10:00, Thu 12:00–13:00");
    expect(option.people.map((p) => p.userId)).toEqual(["friend"]);
    expect(lecture.options.find((o) => o.selected)?.classNo).toBe("G01");
  });

  it("ties the meetings of one class together", () => {
    const lessons = build([g01], "t1");
    const g05Meetings = lessons.filter((l) =>
      classIdsOf(l).includes("CS2103T|Lecture|G05"),
    );
    expect(g05Meetings.map((l) => [l.day, l.start / 60]).sort()).toEqual([
      [0, 10],
      [1, 8],
      [3, 12],
      [4, 16],
    ]);
  });

  it("draws only the meetings someone teaches, and offers the rest", () => {
    const ta = {
      ...g01,
      metaData: [
        { ...g01.metaData[0], isTa: true, slot: "Wednesday|0900|1000" },
        {
          ...g01.metaData[0],
          lessonNo: "G05",
          isTa: true,
          slot: "Thursday|1200|1300",
        },
      ],
    };
    expect(build([ta]).map((l) => [l.day, l.classNos])).toEqual([
      [2, ["G01"]],
      [3, ["G05"]],
    ]);
    const choosing = build([ta], "t1");
    expect(at(choosing, 0, 10)[0]).toMatchObject({ isChoice: true });
    expect(choosing.every((l) => l.alsoAt === "")).toBe(true);
    // Every class here is already taught, but it can still be dropped
    expect(at(choosing, 2, 9)[0].options).toMatchObject([
      { classNo: "G01", selected: true },
    ]);
  });

  it("keeps different online classes apart", () => {
    const online = {
      ...cs2103t,
      semesterData: [
        {
          semester: 1,
          timetable: ["1", "2"].map((classNo) => ({
            ...slot("Tutorial", classNo, "Monday", "1000", "1100"),
            venue: "E-Learn_C",
          })),
        },
      ],
    } as unknown as Module;
    const lessons = buildLessons({
      timetables: [
        timetable("t1", "me", "bg-x", [["CS2103T", "Tutorial", "1"]]),
        timetable("t2", "friend", "bg-y", [["CS2103T", "Tutorial", "2"]]),
      ],
      modules: new Map([["CS2103T", online]]),
      semester: 1,
      colourMode: "module",
    });
    expect(lessons).toHaveLength(2);
  });

  it("names the classes NUSMods doesn't list any more", () => {
    const moved = {
      ...g01,
      metaData: [
        ...g01.metaData,
        { ...g01.metaData[0], slot: "Sunday|0900|1000", isTa: true },
        { ...g01.metaData[0], moduleCode: "NOTLOADED" },
        { ...g01.metaData[0], lessonType: "", lessonNo: "" },
      ],
    };
    const loaded = new Map([["CS2103T", cs2103t]]);
    expect(unlistedClasses(g01, loaded)).toEqual([]);
    expect(unlistedClasses(moved, loaded)).toEqual(["CS2103T lecture"]);
  });
});

describe("withDistinctColours", () => {
  const colours = (...favourites: (string | null)[]) =>
    withDistinctColours(
      favourites.map(
        (colour) =>
          ({ profile: { colour } }) as unknown as TimetableDetailedResponse,
      ),
    ).map((t) => t.profile.colour);

  it("leaves people with different favourites alone", () => {
    expect(colours("bg-pink-400", "bg-sky-400")).toEqual([
      "bg-pink-400",
      "bg-sky-400",
    ]);
  });

  it("lends a colour nobody has chosen to whoever comes second", () => {
    const [first, second, third] = colours(
      "bg-pink-400",
      "bg-pink-400",
      "bg-sky-400",
    );
    expect([first, third]).toEqual(["bg-pink-400", "bg-sky-400"]);
    expect([first, third]).not.toContain(second);
  });
});
