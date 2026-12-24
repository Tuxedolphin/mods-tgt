import { describe, expect, it } from "vitest";
import { safeReturnPath } from "./redirect";

describe("safeReturnPath", () => {
  it("keeps an in-app path and its query", () => {
    expect(safeReturnPath("/planner/abc?x=1")).toBe("/planner/abc?x=1");
  });

  it.each([
    null,
    "",
    "planner/abc",
    "//evil.example/x",
    "/\\evil.example",
    "https://evil.example",
    "javascript:alert(1)",
    "/login",
    "/welcome?action=back",
  ])("rejects %j", (next) => {
    expect(safeReturnPath(next)).toBeUndefined();
  });
});
