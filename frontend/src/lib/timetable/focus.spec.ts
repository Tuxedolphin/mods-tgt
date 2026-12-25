import { describe, expect, it } from "vitest";
import {
  type Crowd,
  crowdRows,
  gatherCrowds,
  isCrowd,
  lessonsOf,
} from "./focus";
import type { GridLesson } from "./week";

const lesson = (key: string, start: number, end: number) =>
  ({ key, day: 1, start: start * 60, end: end * 60 }) as GridLesson;

const shape = (lessons: GridLesson[]) =>
  gatherCrowds(lessons)
    .map((item) => ({
      keys: lessonsOf(item).map((l) => l.key),
      from: item.start / 60,
      to: item.end / 60,
    }))
    .sort((a, b) => a.from - b.from || a.keys[0].localeCompare(b.keys[0]));

describe("gatherCrowds", () => {
  it("leaves two classes at once side by side", () => {
    const lessons = [lesson("A", 10, 12), lesson("B", 10, 12)];
    expect(gatherCrowds(lessons)).toEqual(lessons);
    expect(gatherCrowds([])).toEqual([]);
  });

  it("lists three that meet at once, in order of time", () => {
    expect(
      shape([lesson("A", 14, 16), lesson("B", 14, 15), lesson("C", 12, 15)]),
    ).toEqual([{ keys: ["C", "B", "A"], from: 12, to: 16 }]);
  });

  it("keeps classes that only follow on from a crowd out of it", () => {
    expect(
      shape([
        lesson("A", 10, 12),
        lesson("B", 10, 12),
        lesson("C", 10, 12),
        lesson("D", 12, 14),
      ]),
    ).toEqual([
      { keys: ["A", "B", "C"], from: 10, to: 12 },
      { keys: ["D"], from: 12, to: 14 },
    ]);
  });

  it("doesn't take a chain of classes for a crowd", () => {
    const chain = [
      lesson("A", 9, 11),
      lesson("B", 10, 12),
      lesson("C", 11, 13),
    ];
    expect(gatherCrowds(chain).some(isCrowd)).toBe(false);
  });

  it("never leaves more than two side by side, nor loses a class", () => {
    let seed = 11;
    const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    for (let day = 0; day < 200; day++) {
      const lessons = Array.from({ length: 12 }, (_, i) => {
        const start = 8 + Math.floor(random() * 20) / 2;
        return lesson(`L${i}`, start, start + 1 + Math.floor(random() * 3));
      });
      const items = gatherCrowds(lessons);
      expect(
        items
          .flatMap(lessonsOf)
          .map((l) => l.key)
          .sort(),
      ).toEqual(lessons.map((l) => l.key).sort());
      for (const { start } of items) {
        expect(
          items.filter((i) => i.start <= start && start < i.end).length,
        ).toBeLessThanOrEqual(2);
      }
    }
  });
});

describe("crowdRows", () => {
  const rows = (lessons: GridLesson[]) => {
    const { rows, more } = crowdRows(gatherCrowds(lessons)[0] as Crowd, 3);
    return { rows: rows.map((r) => [r.lesson.key, r.top]), more };
  };

  it("puts each class level with when it starts, or right after the one before", () => {
    expect(
      rows([lesson("A", 12, 15), lesson("B", 14, 16), lesson("C", 14, 15)]),
    ).toEqual({
      rows: [
        ["A", 0],
        ["C", 6],
        ["B", 7],
      ],
      more: 0,
    });
  });

  it("lists from the top when a late class would fall off the end", () => {
    const late = ["B", "C", "D", "E"].map((key) => lesson(key, 13, 14));
    expect(rows([lesson("A", 12, 14), ...late])).toEqual({
      rows: [
        ["A", 0],
        ["B", 1],
        ["C", 2],
        ["D", 3],
        ["E", 4],
      ],
      more: 0,
    });
  });

  it("counts the classes there is no room for", () => {
    const five = ["A", "B", "C", "D", "E"].map((key) => lesson(key, 10, 11));
    expect(rows(five)).toEqual({
      rows: [
        ["A", 0],
        ["B", 1],
      ],
      more: 3,
    });
  });
});
