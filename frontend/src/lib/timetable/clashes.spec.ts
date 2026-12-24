import { describe, expect, it } from "vitest";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { Module, RawLesson } from "#lib/types/modules.js";
import { clashesIn } from "./clashes";

const lesson = (
  day: string,
  startTime: string,
  endTime: string,
  more: Partial<RawLesson> = {},
): RawLesson => ({
  classNo: "1",
  lessonType: "Lecture",
  day,
  startTime,
  endTime,
  size: 1,
  venue: "LT1",
  weeks: [1, 2, 3],
  ...more,
});
const module = (timetable: RawLesson[], examDate?: string) =>
  ({
    semesterData: [{ semester: 1, timetable, examDate, examDuration: 120 }],
  }) as unknown as Module;
const taking = (
  moduleCode: string,
  more: Partial<TimetableModule> = {},
): TimetableModule => ({
  moduleCode,
  lessonType: "Lecture",
  lessonNo: "1",
  colour: "",
  ...more,
});

describe("clashesIn", () => {
  const clashes = (
    a: Module,
    b: Module,
    metaData = [taking("AA1000"), taking("BB1000")],
  ) =>
    clashesIn(
      metaData,
      new Map([
        ["AA1000", a],
        ["BB1000", b],
      ]),
      1,
    );

  it("finds classes that overlap and says when", () => {
    expect(
      clashes(
        module([lesson("Thursday", "1000", "1200")]),
        module([lesson("Thursday", "1100", "1300")]),
      ),
    ).toEqual([
      { modules: ["AA1000", "BB1000"], kind: "class", when: "Thu 11:00" },
    ]);
  });

  it("allows classes back to back, on other days or in other weeks", () => {
    const morning = module([lesson("Monday", "1000", "1200")]);
    for (const other of [
      lesson("Monday", "1200", "1300"),
      lesson("Tuesday", "1000", "1200"),
      lesson("Monday", "1000", "1200", { weeks: [4, 5] }),
    ]) {
      expect(clashes(morning, module([other]))).toEqual([]);
    }
  });

  it("leaves out classes that are skipped, but not their exams", () => {
    const exam = "2027-05-03T06:00:00.000Z";
    const monday = module([lesson("Monday", "1000", "1200")], exam);
    const found = clashesIn(
      [taking("AA1000"), taking("BB1000")],
      new Map([
        ["AA1000", monday],
        ["BB1000", monday],
      ]),
      1,
      [{ moduleCode: "BB1000", lessonType: "Lecture" }],
    );
    expect(found.map((c) => c.kind)).toEqual(["exam"]);
  });

  it("counts a class listed in two venues once", () => {
    expect(
      clashes(
        module([
          lesson("Monday", "1000", "1200"),
          lesson("Monday", "1000", "1200", { venue: "LT2" }),
        ]),
        module([lesson("Monday", "1000", "1200")]),
      ),
    ).toHaveLength(1);
  });

  it("lets a TA teach two classes held together, but not in two rooms", () => {
    const teaching = ["1", "2"].map((lessonNo) =>
      taking("AA1000", { lessonNo, isTa: true }),
    );
    const inRooms = (first: string, second: string) =>
      clashesIn(
        teaching,
        new Map([
          [
            "AA1000",
            module([
              lesson("Friday", "1600", "1800", { venue: first }),
              lesson("Friday", "1600", "1800", { classNo: "2", venue: second }),
            ]),
          ],
        ]),
        1,
      );
    expect(inRooms("LT1", "LT1")).toEqual([]);
    expect(inRooms("LT1", "LT2")).toHaveLength(1);
  });

  it("finds exams that overlap, in Singapore time, except for a module being taught", () => {
    const a = module([], "2027-05-03T06:00:00.000Z");
    const b = module([], "2027-05-03T07:00:00.000Z");
    expect(clashes(a, b)).toEqual([
      { modules: ["AA1000", "BB1000"], kind: "exam", when: "3 May 15:00" },
    ]);
    expect(
      clashes(a, b, [taking("AA1000"), taking("BB1000", { isTa: true })]),
    ).toEqual([]);
  });
});
