import { describe, expect, it } from "vitest";
import { readShareLink, parse_mods_link } from "./nusmods_parser";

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
    expect(new Set(result.mods_info.map((m) => m.moduleCode)).size).toBe(2);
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
    expect(new Set(parse(link).mods_info.map((m) => m.moduleCode))).toEqual(
      new Set(["CS2100", "MA1521"]),
    );
    expect(lessons(link)).not.toContainEqual(
      expect.stringMatching(/^(hidden|ta) /),
    );
  });

  it("reads every meeting of the modules being taught", () => {
    const several = parse(
      "https://nusmods.com/timetable/sem-1/share?CS2100=LAB:(2|TUE|1600|1800|AS6-0421|3_4_5,7|FRI|0900|1000|COM1-0114|3_4_5);TUT:(3|MON|1000|1100|COM1-0208|1_2)&CS1231S=XYZ:1,TUT:08&ta=CS2100",
    ).mods_info;
    expect(several).toEqual([
      {
        moduleCode: "CS2100",
        lessonType: "Laboratory",
        lessonNo: "2",
        slot: "Tuesday|1600|1800",
        isTa: true,
        colour: "bg-sky-400",
      },
      {
        moduleCode: "CS2100",
        lessonType: "Laboratory",
        lessonNo: "7",
        slot: "Friday|0900|1000",
        isTa: true,
        colour: "bg-sky-400",
      },
      {
        moduleCode: "CS2100",
        lessonType: "Tutorial",
        lessonNo: "3",
        slot: "Monday|1000|1100",
        isTa: true,
        colour: "bg-sky-400",
      },
      {
        moduleCode: "CS1231S",
        lessonType: "Tutorial",
        lessonNo: "08",
        colour: "bg-sky-400",
      },
    ]);
  });

  it("reads the classes taught from older links", () => {
    const { mods_info } = parse(
      "https://nusmods.com/timetable/sem-1/share?CS2100=LEC:1,TUT:3&ta=CS2100(TUT:2,TUT:3,LAB:1),CS2106(TUT:8)",
    );
    expect(
      mods_info.map((m) => [m.moduleCode, m.lessonType, m.lessonNo, m.isTa]),
    ).toEqual([
      ["CS2100", "Tutorial", "2", true],
      ["CS2100", "Tutorial", "3", true],
      ["CS2100", "Laboratory", "1", true],
      ["CS2106", "Tutorial", "8", true],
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

  it.each([
    ["https://nusmods.link/abc123", /Short nusmods.link links/],
    [
      "https://example.com/timetable/sem-1/share?CS2100=LEC:1",
      /isn't a NUSMods link/,
    ],
    ["javascript:alert(1)", /isn't a link/],
    [
      "https://nusmods.com/timetable/sem-9/share?CS2100=LEC:1",
      /semester Mods Together doesn't know/,
    ],
  ])("explains what's wrong with %s", (link, message) => {
    const result = parse_mods_link(link, "");
    expect(result.isErr() && result.error).toMatch(message);
  });
});

describe("readShareLink", () => {
  const link =
    "https://nusmods.com/timetable/sem-2/share?CS2100=LEC:1,TUT:3&MA1521=LEC:2";

  it("lists the modules found", () => {
    const result = readShareLink(link, "bg-sky-400");
    expect(result.isOk() && result.value).toMatchObject({
      semester: 2,
      moduleCodes: ["CS2100", "MA1521"],
    });
  });

  it("refuses a link for a different semester", () => {
    const result = readShareLink(link, "bg-sky-400", 1);
    expect(result.isErr() && result.error).toBe(
      "That link is for Semester 2, but this timetable is for Semester 1.",
    );
  });

  it("keeps modules without classes, and says which", () => {
    const result = readShareLink(
      "https://nusmods.com/timetable/sem-1/share?ACC1701XC=SEC:C3&CFG1002=&IS3103=REC:G12,LEC:1&hidden=IS3103",
      "bg-sky-400",
    );
    expect(result.isOk() && result.value).toMatchObject({
      moduleCodes: ["ACC1701XC", "CFG1002", "IS3103"],
      withoutClasses: ["CFG1002"],
    });
  });

  it("says which modules need a fresh link, as the old one held positions, not classes", () => {
    const link =
      "https://nusmods.com/timetable/sem-1/share?CS2100=LAB:(1,2);TUT:(3)&ta=CS2100";
    const alone = readShareLink(link, "bg-sky-400");
    expect(alone.isErr() && alone.error).toMatch(/old NUSMods format/);

    const mixed = readShareLink(`${link}&MA1521=LEC:1`, "bg-sky-400");
    expect(mixed.isOk() && mixed.value).toMatchObject({
      moduleCodes: ["MA1521"],
      outdated: ["CS2100"],
    });
  });

  it("refuses a link with no modules", () => {
    const result = readShareLink(
      "https://nusmods.com/timetable/sem-1/share",
      "",
    );
    expect(result.isErr() && result.error).toMatch(/no modules/);
  });
});
