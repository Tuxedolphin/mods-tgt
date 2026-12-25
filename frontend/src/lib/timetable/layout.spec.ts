import { describe, expect, it } from "vitest";
import { layoutDay, type Placement, type TimeRange } from "./layout";

type Lesson = TimeRange & { name: string };

const hhmm = (time: string) =>
  Number(time.slice(0, 2)) * 60 + Number(time.slice(2, 4));

function lesson(name: string, from: string, to: string): Lesson {
  return { name, start: hhmm(from), end: hhmm(to) };
}

function layout(lessons: Lesson[], weightOf?: (lesson: Lesson) => number) {
  const placed = layoutDay(lessons, (l) => l, weightOf);
  return Object.fromEntries(placed.map((p) => [p.item.name, p]));
}

const overlaps = (a: TimeRange, b: TimeRange) =>
  a.start < b.end && b.start < a.end;

/** No two lessons that share time may share horizontal space. */
function expectNoVisualOverlap(placed: Placement<Lesson>[]) {
  for (const p of placed) {
    expect(p.span).toBeGreaterThanOrEqual(1);
    expect(p.column + p.span).toBeLessThanOrEqual(p.columns);
  }
  for (const a of placed) {
    for (const b of placed) {
      if (a === b || !overlaps(a.item, b.item)) continue;
      // Overlapping lessons are in the same cluster, so their fractions are comparable
      expect(a.columns).toBe(b.columns);
      const sharesSpace =
        a.column < b.column + b.span && b.column < a.column + a.span;
      expect(sharesSpace, `${a.item.name} and ${b.item.name}`).toBe(false);
    }
  }
}

describe("layoutDay", () => {
  it("gives separate lessons the full width", () => {
    const result = layout([
      lesson("A", "0800", "0900"),
      lesson("B", "0900", "1000"),
    ]);
    expect(result.A).toMatchObject({ column: 0, columns: 1, span: 1 });
    expect(result.B).toMatchObject({ column: 0, columns: 1, span: 1 });
  });

  it("splits partially overlapping lessons evenly", () => {
    // The old layout only grouped lessons fully inside another, so these overlapped
    const result = layout([
      lesson("Lecture", "1000", "1200"),
      lesson("Lab", "1100", "1300"),
    ]);
    expect(result.Lecture).toMatchObject({ column: 0, columns: 2, span: 1 });
    expect(result.Lab).toMatchObject({ column: 1, columns: 2, span: 1 });
  });

  it("puts a 1-hour lesson beside the 2-hour lesson it sits inside", () => {
    const result = layout([
      lesson("Short", "1000", "1100"),
      lesson("Long", "1000", "1200"),
    ]);
    expect(result.Long.column).toBe(0);
    expect(result.Short.column).toBe(1);
    expect(result.Short.columns).toBe(2);
  });

  it("reuses a column once its lesson has ended", () => {
    const result = layout([
      lesson("A", "0800", "1000"),
      lesson("B", "0900", "1100"),
      lesson("C", "1000", "1200"),
    ]);
    expect(result.C).toMatchObject({ column: 0, columns: 2, span: 1 });
  });

  it("widens a lesson into a free column beside it", () => {
    const result = layout([
      lesson("A", "0900", "1100"),
      lesson("B", "0900", "1000"),
      lesson("C", "0900", "1000"),
      lesson("D", "1000", "1100"),
    ]);
    expect(result.D).toMatchObject({ column: 1, columns: 3, span: 2 });
  });

  it("places lessons with identical times side by side", () => {
    const result = layout([
      lesson("A", "1400", "1600"),
      lesson("B", "1400", "1600"),
      lesson("C", "1400", "1600"),
    ]);
    expect(new Set(Object.values(result).map((p) => p.column))).toEqual(
      new Set([0, 1, 2]),
    );
  });

  it("handles half-hour times", () => {
    const result = layout([
      lesson("A", "0830", "1000"),
      lesson("B", "0930", "1030"),
      lesson("C", "1030", "1130"),
    ]);
    expect(result.A.columns).toBe(2);
    expect(result.C).toMatchObject({ column: 0, columns: 1 });
  });

  it("lays out a crowded NUS Monday without any overlap", () => {
    // Real Semester 1 AY2026/27 lessons that reproduced the thin, uneven columns
    const monday = [
      lesson("CS2030S Lecture", "1200", "1400"),
      lesson("CS2040S Laboratory", "1000", "1200"),
      lesson("CS2100 Tutorial", "0800", "0900"),
      lesson("CS2100 Laboratory", "0900", "1000"),
      lesson("CS2103T Lecture", "1000", "1200"),
      lesson("CS2103T Lecture 2", "1400", "1600"),
      lesson("MA1521 Lecture", "1000", "1200"),
      lesson("MA2001 Tutorial", "1000", "1100"),
      lesson("MA2001 Lecture", "1200", "1400"),
      lesson("ST2334 Tutorial", "1000", "1100"),
      lesson("CS1231S Tutorial", "0800", "1000"),
      lesson("GEA1000 Tutorial", "0900", "1200"),
      lesson("IS1108 Tutorial", "0900", "1100"),
      lesson("CS2106 Tutorial", "0900", "1000"),
      lesson("CS2106 Laboratory", "0900", "1000"),
    ];
    const placed = layoutDay(monday, (l) => l);

    expect(placed).toHaveLength(monday.length);
    expectNoVisualOverlap(placed);
    // 08:00 to 12:00 chains into one cluster, so those lessons share one width
    const morning = placed.filter((p) => p.item.end <= hhmm("1200"));
    expect(new Set(morning.map((p) => p.columns)).size).toBe(1);
    // The afternoon is a separate, narrower cluster
    const late = placed.find((p) => p.item.name === "CS2103T Lecture 2")!;
    expect(late.columns).toBeLessThan(morning[0].columns);
  });

  it("puts a heavier lesson first and gives it more of the width", () => {
    const result = layout(
      [
        lesson("Theirs", "1000", "1300"),
        lesson("Mine", "1100", "1200"),
        lesson("Alone", "1400", "1500"),
      ],
      (l) => (l.name === "Mine" ? 2 : 1),
    );
    expect(result.Mine).toMatchObject({ column: 0, columns: 3, span: 2 });
    expect(result.Theirs).toMatchObject({ column: 2, columns: 3, span: 1 });
    expect(result.Alone).toMatchObject({ column: 0, columns: 1, span: 1 });
  });

  it("asks for no extra width when every lesson is as heavy", () => {
    const pair = [lesson("A", "1000", "1200"), lesson("B", "1000", "1200")];
    expect(layout(pair, () => 2)).toEqual(layout(pair));
  });

  it("never overlaps lessons in random days", () => {
    let seed = 7;
    const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    for (let day = 0; day < 200; day++) {
      const lessons = Array.from(
        { length: 1 + Math.floor(random() * 12) },
        (_, i) => {
          const start = 480 + Math.floor(random() * 24) * 30;
          return {
            name: `L${i}`,
            start,
            end: start + 30 * (1 + Math.floor(random() * 6)),
          };
        },
      );
      expectNoVisualOverlap(layoutDay(lessons, (l) => l));
      const weights = [1, 1.5, 2];
      expectNoVisualOverlap(
        layoutDay(
          lessons,
          (l) => l,
          (l) => weights[Number(l.name.slice(1)) % 3],
        ),
      );
    }
  });
});
