import { describe, expect, it, vi } from "vitest";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { RawLesson } from "#lib/types/modules.js";
import {
  withClass,
  withModule,
  withoutModule,
  withTaughtMeeting,
  withTeaching,
} from "./modules";

vi.mock("#lib/stores/roomHub.js", () => ({ roomHub: {} }));

const cs2100: TimetableModule[] = [
  { moduleCode: "CS2100", lessonType: "Lecture", lessonNo: "1", colour: "c" },
  { moduleCode: "CS2100", lessonType: "Tutorial", lessonNo: "01", colour: "c" },
];
const lesson = (lessonType: string, classNo: string) =>
  ({ lessonType, classNo }) as RawLesson;

describe("module edits", () => {
  it("adds the first class of each lesson type", () => {
    const result = withModule(
      [],
      "MA1521",
      [lesson("Lecture", "1"), lesson("Lecture", "2"), lesson("Tutorial", "3")],
      "bg-x",
    );
    expect(result).toEqual([
      {
        moduleCode: "MA1521",
        lessonType: "Lecture",
        lessonNo: "1",
        colour: "bg-x",
      },
      {
        moduleCode: "MA1521",
        lessonType: "Tutorial",
        lessonNo: "3",
        colour: "bg-x",
      },
    ]);
  });

  it("switches one lesson type's class without touching the input", () => {
    const result = withClass(cs2100, "CS2100", "Tutorial", "07");
    expect(result.map((m) => m.lessonNo)).toEqual(["1", "07"]);
    expect(cs2100[1].lessonNo).toBe("01");
  });

  it("removes every lesson of a module", () => {
    expect(withoutModule(cs2100, "CS2100")).toEqual([]);
  });
});

describe("teaching a module", () => {
  const meeting = (lessonType: string, classNo: string, day: string) =>
    ({
      lessonType,
      classNo,
      day,
      startTime: "1000",
      endTime: "1200",
    }) as RawLesson;
  const meetings = [
    meeting("Lecture", "1", "Monday"),
    meeting("Lecture", "1", "Friday"),
    meeting("Tutorial", "01", "Tuesday"),
    meeting("Tutorial", "02", "Wednesday"),
  ];
  const brief = (modules: TimetableModule[]) =>
    modules.map((m) => `${m.lessonType} ${m.lessonNo} ${m.slot ?? ""}`.trim());
  const other = { ...cs2100[0], moduleCode: "MA1521" };
  const taught = withTeaching([...cs2100, other], "CS2100", meetings, true);

  it("starts from the classes taken, meeting by meeting", () => {
    expect(brief(taught)).toEqual([
      "Lecture 1 Monday|1000|1200",
      "Lecture 1 Friday|1000|1200",
      "Tutorial 01 Tuesday|1000|1200",
      "Lecture 1",
    ]);
    expect(taught[3]).toBe(other);
  });

  it("adds and drops single meetings, but never the last", () => {
    const toggle = (
      modules: TimetableModule[],
      lessonType: string,
      classNo: string,
      day: string,
    ) =>
      withTaughtMeeting(modules, "CS2100", meetings, {
        lessonType,
        lessonNo: classNo,
        slot: `${day}|1000|1200`,
      })!;
    let modules = toggle(taught, "Tutorial", "02", "Wednesday");
    expect(brief(modules)).toContain("Tutorial 02 Wednesday|1000|1200");
    modules = toggle(modules, "Lecture", "1", "Monday");
    modules = toggle(modules, "Lecture", "1", "Friday");
    modules = toggle(modules, "Tutorial", "01", "Tuesday");
    expect(brief(modules.filter((m) => m.isTa))).toEqual([
      "Tutorial 02 Wednesday|1000|1200",
    ]);
    expect(toggle(modules, "Tutorial", "02", "Wednesday")).toBeNull();
  });

  it("keeps a class whose time NUSMods has changed", () => {
    const stale = { ...taught[2], slot: "Tuesday|1400|1600" };
    const edited = withTaughtMeeting([stale], "CS2100", meetings, {
      lessonType: "Tutorial",
      lessonNo: "02",
      slot: "Wednesday|1000|1200",
    });
    expect(edited).toHaveLength(2);
    expect(edited![0]).toEqual(stale);
  });

  it("goes back to one whole class of every type", () => {
    const onlyTutorial = taught.filter((m) => m.lessonType === "Tutorial");
    const taken = withTeaching(onlyTutorial, "CS2100", meetings, false);
    expect(brief(taken).sort()).toEqual(["Lecture 1", "Tutorial 01"]);
    expect(taken.some((m) => m.isTa || m.slot)).toBe(false);
  });

  it("leaves a module NUSMods no longer lists alone", () => {
    expect(withTeaching(cs2100, "CS2100", [], true)).toEqual(cs2100);
  });
});
