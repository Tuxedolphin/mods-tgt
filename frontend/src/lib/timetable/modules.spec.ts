import { describe, expect, it, vi } from "vitest";
import type { TimetableModule } from "#lib/types/db_raw_types.js";
import type { RawLesson } from "#lib/types/modules.js";
import { withClass, withModule, withoutModule } from "./modules";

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
