import { get } from "svelte/store";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  dismissToast,
  notify,
  pauseToasts,
  resumeToasts,
  toasts,
} from "./toasts";

describe("toasts", () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    resumeToasts();
    for (const t of get(toasts)) dismissToast(t.id);
    vi.useRealTimers();
  });

  it("dismisses successes on their own but keeps errors", () => {
    notify.success("Saved.");
    notify.error("Couldn't save.");
    vi.advanceTimersByTime(60_000);
    expect(get(toasts).map((t) => t.message)).toEqual(["Couldn't save."]);
  });

  it("holds a toast while paused and gives back the time left", () => {
    notify.success("Saved.");
    vi.advanceTimersByTime(3000);
    pauseToasts();
    vi.advanceTimersByTime(10_000);
    expect(get(toasts)).toHaveLength(1);
    resumeToasts();
    vi.advanceTimersByTime(999);
    expect(get(toasts)).toHaveLength(1);
    vi.advanceTimersByTime(1);
    expect(get(toasts)).toHaveLength(0);
  });

  it("doesn't stack the same message twice", () => {
    notify.error("Can't reach the server.");
    notify.error("Can't reach the server.");
    expect(get(toasts)).toHaveLength(1);
  });
});
