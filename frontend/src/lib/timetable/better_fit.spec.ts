import { get } from "svelte/store";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { currentlySelectedMods } from "$lib/shared/shared.svelte";
import { roomHub } from "$lib/stores/roomHub";
import { notify } from "$lib/stores/toasts";
import type {
  LessonChange,
  TimetableDetailedResponse,
} from "$lib/types/db_raw_types";
import { applyChanges, isOutdated, withChanges } from "./better_fit";

vi.mock("$lib/stores/roomHub", () => ({
  roomHub: { edit: vi.fn(async () => true) },
}));
vi.mock("$lib/stores/toasts", () => ({ notify: { info: vi.fn() } }));
vi.mock("$lib/shared/shared.svelte", async () => {
  const { writable } = await import("svelte/store");
  return { currentlySelectedMods: writable([]) };
});

const timetable = (id: string, lessonNo: string) =>
  ({
    id,
    name: id,
    metaData: [
      { moduleCode: "CS2100", lessonType: "Tutorial", lessonNo, colour: "" },
    ],
  }) as unknown as TimetableDetailedResponse;

const change = (timetableId: string, from: string, to: string) =>
  ({
    userId: timetableId,
    timetableId,
    moduleCode: "CS2100",
    lessonType: "Tutorial",
    from,
    to,
  }) satisfies LessonChange;

const classes = (timetables = get(currentlySelectedMods)) =>
  timetables.map((t) => t.metaData[0].lessonNo);

beforeEach(() => {
  vi.clearAllMocks();
  currentlySelectedMods.set([timetable("a", "1"), timetable("b", "2")]);
});

it("previews changes without touching the real timetables", () => {
  const preview = withChanges(get(currentlySelectedMods), [
    change("a", "1", "2"),
  ]);
  expect(classes(preview)).toEqual(["2", "2"]);
  expect(classes()).toEqual(["1", "2"]);
});

it("spots a suggestion made before someone's edit", () => {
  const now = get(currentlySelectedMods);
  expect(isOutdated(now, [change("a", "1", "2")])).toBe(false);
  expect(isOutdated(now, [change("a", "3", "2")])).toBe(true);
  expect(isOutdated(now, [change("gone", "1", "2")])).toBe(true);
});

describe("applyChanges", () => {
  const undo = () => vi.mocked(notify.info).mock.calls[0][1]!.run();

  it("moves everyone's classes and can take them back", async () => {
    expect(
      await applyChanges([change("a", "1", "5"), change("b", "2", "5")]),
    ).toBe(true);
    expect(classes()).toEqual(["5", "5"]);
    expect(roomHub.edit).toHaveBeenCalledTimes(2);

    undo();
    await vi.waitFor(() => expect(classes()).toEqual(["1", "2"]));
  });

  it("leaves a class moved again since where it is", async () => {
    await applyChanges([change("a", "1", "5"), change("b", "2", "5")]);
    currentlySelectedMods.update(([a, b]) => [
      { ...a, metaData: [{ ...a.metaData[0], lessonNo: "7" }] },
      b,
    ]);

    undo();
    await vi.waitFor(() => expect(classes()).toEqual(["7", "2"]));
  });

  it("stops and offers no undo when the room refuses", async () => {
    vi.mocked(roomHub.edit).mockResolvedValueOnce(false);
    expect(
      await applyChanges([change("a", "1", "5"), change("b", "2", "5")]),
    ).toBe(false);
    expect(roomHub.edit).toHaveBeenCalledTimes(1);
    expect(notify.info).not.toHaveBeenCalled();
  });
});
