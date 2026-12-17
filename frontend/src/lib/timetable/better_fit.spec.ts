import { get } from "svelte/store";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { currentlySelectedMods } from "#lib/shared/shared.svelte.js";
import { roomHub } from "#lib/stores/roomHub.js";
import { notify } from "#lib/stores/toasts.js";
import type {
  LessonChange,
  TimetableDetailedResponse,
} from "#lib/types/db_raw_types.js";
import { applyChanges, isOutdated, withChanges } from "./better_fit";

vi.mock("#lib/stores/roomHub.js", () => ({
  roomHub: { edit: vi.fn(async () => true) },
}));
vi.mock("#lib/stores/toasts.js", () => ({ notify: { info: vi.fn() } }));
vi.mock("#lib/shared/shared.svelte.js", async () => {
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

describe("isOutdated", () => {
  const classes = (classNo: string) => [
    { moduleCode: "CS2100", lessonType: "Tutorial", classNo },
  ];
  const suggestion = {
    basedOn: {
      timetables: { a: classes("1"), b: classes("2") },
      keptTimes: ["lunch"],
    },
  };
  const lunch = [{ id: "lunch" }];

  it("accepts the timetables it was made from, even if someone joined", () => {
    const joined = [...get(currentlySelectedMods), timetable("c", "9")];
    expect(isOutdated(suggestion, joined, lunch)).toBe(false);
  });

  it("spots moved classes, new modules, missing people and other kept times", () => {
    const [a, b] = get(currentlySelectedMods);
    const extra = { ...b, metaData: [...b.metaData, ...a.metaData] };
    expect(isOutdated(suggestion, [a, timetable("b", "3")], lunch)).toBe(true);
    expect(isOutdated(suggestion, [a, extra], lunch)).toBe(true);
    expect(isOutdated(suggestion, [a], lunch)).toBe(true);
    expect(isOutdated(suggestion, [a, b], [])).toBe(true);
  });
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

  it("stops when the room refuses, offering to undo what was moved", async () => {
    vi.mocked(roomHub.edit)
      .mockResolvedValueOnce(true)
      .mockResolvedValueOnce(false);
    expect(
      await applyChanges([change("a", "1", "5"), change("b", "2", "5")]),
    ).toBe(false);
    expect(notify.info).toHaveBeenCalledWith(
      "Moved 1 of 2 classes.",
      expect.anything(),
    );
    undo();
    await vi.waitFor(() => expect(classes()[0]).toBe("1"));
  });
});
