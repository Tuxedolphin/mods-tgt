import { describe, expect, it } from "vitest";
import type { ModSummary } from "#lib/types/mod_summaries.js";
import { searchModules } from "./module_search";

const mod = (moduleCode: string, title: string, semesters = [1, 2]) => ({
  moduleCode,
  title,
  semesters,
});

const modules: ModSummary[] = [
  mod("CS1101S", "Programming Methodology"),
  mod("CS2100", "Computer Organisation"),
  mod("CS2100R", "Computer Organisation Lab", [2]),
  mod("CS2103T", "Software Engineering"),
  mod("ACS2100", "Accounting Systems"),
  mod("MA1521", "Calculus for Computing"),
  mod("GEA1000", "Quantitative Reasoning with Data"),
];

const codes = (query: string, semester = 1) =>
  searchModules(modules, query, semester).map((m) => m.moduleCode);

describe("searchModules", () => {
  it("returns nothing for a blank query", () => {
    expect(codes("   ")).toEqual([]);
  });

  it("puts an exact code first, then code prefixes, then codes containing the query", () => {
    expect(codes("cs2100")).toEqual(["CS2100", "CS2100R", "ACS2100"]);
  });

  it("ignores case and spaces inside a code", () => {
    expect(codes("cs 2103t")).toEqual(["CS2103T"]);
  });

  it("ranks modules offered this semester above ones that aren't", () => {
    expect(codes("cs2100r", 1)).toEqual(["CS2100R"]);
    expect(codes("computer org", 1)).toEqual(["CS2100", "CS2100R"]);
  });

  it("matches titles, preferring the start of the title and of a word", () => {
    expect(codes("comput")).toEqual(["CS2100", "CS2100R", "MA1521"]);
    expect(codes("data")).toEqual(["GEA1000"]);
  });

  it("caps the number of results", () => {
    expect(searchModules(modules, "s", 1, 2)).toHaveLength(2);
  });
});
