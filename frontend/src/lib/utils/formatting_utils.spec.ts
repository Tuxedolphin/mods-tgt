import { describe, expect, it } from "vitest";
import { format_semester_name, planningDefaults } from "./formatting_utils";

describe("planningDefaults", () => {
  it.each([
    ["2026-09-01", "2026-2027", 1],
    ["2026-12-16", "2026-2027", 2],
    ["2027-03-01", "2026-2027", 2],
    ["2027-05-15", "2027-2028", 1],
    ["2027-08-01", "2027-2028", 1],
  ])("on %s plans %s semester %i", (date, academicYear, semester) => {
    const defaults = planningDefaults(new Date(`${date}T12:00:00`));
    expect(defaults.academicYear).toBe(academicYear);
    expect(defaults.semester).toBe(semester);
    expect(defaults.academicYears[0]).toBe(academicYear);
    expect(defaults.academicYears).toHaveLength(3);
  });
});

describe("format_semester_name", () => {
  it("names special terms in sentence case", () => {
    expect(format_semester_name(3)).toBe("Special term 1");
  });
});
