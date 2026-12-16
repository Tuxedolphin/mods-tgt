import { describe, expect, it } from "vitest";
import { parse_mods_link } from "./nusmods_parser";

const parse = (link: string) => parse_mods_link(link, "bg-sky-400").unwrap();
const lessons = (link: string) =>
  parse(link).mods_info.map(
    (m) => `${m.moduleCode} ${m.lessonType} ${m.lessonNo}`,
  );

describe("parse_mods_link", () => {
  it("reads a NUSMods share link", () => {
    const result = parse(
      "https://nusmods.com/timetable/sem-1/share?CS2030S=REC:02,LAB:12A,LEC:1&CS2040S=LAB:12,LEC:1",
    );
    expect(result.semester_no).toBe(1);
    expect(result.no_mods_detected).toBe(2);
    expect(
      lessons(
        "https://nusmods.com/timetable/sem-1/share?CS2030S=REC:02,LAB:12A,LEC:1",
      ),
    ).toEqual([
      "CS2030S Recitation 02",
      "CS2030S Laboratory 12A",
      "CS2030S Lecture 1",
    ]);
  });

  it("reads special terms", () => {
    expect(
      parse("https://nusmods.com/timetable/st-ii/share?CS1010=LEC:1")
        .semester_no,
    ).toBe(4);
  });

  it("ignores the hidden and TA lists", () => {
    // Before, these became modules called "hidden" and "ta" with no lesson type
    const link =
      "https://nusmods.com/timetable/sem-2/share?CS2100=LEC:1,TUT:3&MA1521=LEC:1&hidden=MA1521&ta=CS2100(TUT:2,LAB:1)";
    expect(parse(link).no_mods_detected).toBe(2);
    expect(lessons(link)).not.toContainEqual(
      expect.stringMatching(/^(hidden|ta) /),
    );
  });

  it("reads the TA format and skips unknown lesson types", () => {
    expect(
      lessons(
        "https://nusmods.com/timetable/sem-1/share?CS2100=LAB:(1,2);TUT:(3)&CS1231S=XYZ:1,TUT:08",
      ),
    ).toEqual([
      "CS2100 Laboratory 1",
      "CS2100 Tutorial 3",
      "CS1231S Tutorial 08",
    ]);
  });

  it("rejects links without a semester", () => {
    expect(
      parse_mods_link(
        "https://nusmods.com/timetable/share?CS2100=LEC:1",
        "",
      ).isErr(),
    ).toBe(true);
    expect(parse_mods_link("not a link", "").isErr()).toBe(true);
  });
});
