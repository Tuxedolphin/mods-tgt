import { Ok } from "ts-results-es";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { page } from "vitest/browser";
import { render } from "vitest-browser-svelte";
import type { HandleAvailabilityResponse } from "$lib/types/db_raw_types";
import HandleField from "./HandleField.svelte";

const replies = new Map<
  string,
  { delay: number; reply: HandleAvailabilityResponse }
>();

vi.mock("$lib/utils/db_operations", () => ({
  check_handle: (handle: string) => {
    const { delay, reply } = replies.get(handle) ?? {
      delay: 0,
      reply: { available: true, reason: null },
    };
    return new Promise((resolve) =>
      setTimeout(() => resolve(Ok(reply)), delay),
    );
  },
}));

const status = () => page.getByRole("paragraph").filter({ hasText: /./ });

describe("HandleField", () => {
  beforeEach(() => replies.clear());

  it("says nothing until the user types", async () => {
    render(HandleField, { value: "taken-by-me" });
    await new Promise((r) => setTimeout(r, 600));
    expect(document.querySelector("#handle-status")?.textContent?.trim()).toBe(
      "",
    );
  });

  it("explains why a handle can't be used", async () => {
    replies.set("ab", {
      delay: 0,
      reply: { available: false, reason: "tooShort" },
    });
    render(HandleField, { value: "" });
    await page.getByRole("textbox").fill("ab");
    await expect
      .element(status())
      .toHaveTextContent("Handles need at least 4 characters.");
  });

  it("shows the answer for the latest handle, not a slower earlier one", async () => {
    replies.set("first", {
      delay: 1500,
      reply: { available: false, reason: "taken" },
    });
    replies.set("second", {
      delay: 0,
      reply: { available: true, reason: null },
    });
    render(HandleField, { value: "" });
    const input = page.getByRole("textbox");
    await input.fill("first");
    // Let the first check start, then type again before it answers
    await new Promise((r) => setTimeout(r, 500));
    await input.fill("second");
    await expect
      .element(status())
      .toHaveTextContent("That handle is available.");
    await new Promise((r) => setTimeout(r, 1500));
    await expect
      .element(status())
      .toHaveTextContent("That handle is available.");
  });
});
