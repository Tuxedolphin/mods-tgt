export interface TimeRange {
  /** Minutes from midnight. */
  start: number;
  end: number;
}

/** Where an item sits, in units of the narrowest column. Without weights a unit is a column. */
export interface Placement<T> {
  item: T;
  /** Units to the left of the item within its cluster. */
  column: number;
  /** Units across the cluster; every item in a cluster shares this scale. */
  columns: number;
  /** Units the item covers, widened into free neighbours on its right. */
  span: number;
}

const overlap = (a: TimeRange, b: TimeRange) =>
  a.start < b.end && b.start < a.end;

/**
 * Lays out one day of lessons side by side the way calendar week views do. Lessons that overlap,
 * directly or through a chain of other lessons, form a cluster that shares one set of columns;
 * each lesson takes the first column that is free while it runs, then widens to the right
 * while the next column has nothing at the same time. Heavier lessons settle first, so they are
 * leftmost, and their columns are wider in proportion.
 */
export function layoutDay<T>(
  items: readonly T[],
  rangeOf: (item: T) => TimeRange,
  weightOf: (item: T) => number = () => 1,
): Placement<T>[] {
  // Longer lessons first among equal starts, so they settle in the leftmost columns
  const sorted = items
    .map((item) => {
      const { start, end } = rangeOf(item);
      return { item, start, end, weight: weightOf(item) };
    })
    .sort((a, b) => a.start - b.start || b.end - a.end);

  const clusters: (typeof sorted)[] = [];
  let clusterEnd = -Infinity;
  for (const lesson of sorted) {
    if (lesson.start >= clusterEnd) clusters.push([]);
    clusters.at(-1)!.push(lesson);
    clusterEnd = Math.max(clusterEnd, lesson.end);
  }

  return clusters.flatMap((cluster) => {
    const columns: (typeof sorted)[] = [];
    const isFree = (column: number, lesson: TimeRange) =>
      !columns[column].some((other) => overlap(other, lesson));

    const placed = cluster
      .toSorted((a, b) => b.weight - a.weight)
      .map((lesson) => {
        let column = columns.findIndex((_, i) => isFree(i, lesson));
        if (column === -1) column = columns.push([]) - 1;
        columns[column].push(lesson);
        return { lesson, column };
      });

    const heaviest = columns.map((c) => Math.max(...c.map((l) => l.weight)));
    const narrowest = Math.min(...heaviest);
    const widths = heaviest.map((width) => width / narrowest);
    const across = (from: number, to: number) =>
      widths.slice(from, to).reduce((sum, width) => sum + width, 0);
    return placed.map(({ lesson, column }) => {
      let end = column + 1;
      while (end < columns.length && isFree(end, lesson)) end++;
      return {
        item: lesson.item,
        column: across(0, column),
        columns: across(0, columns.length),
        span: across(column, end),
      };
    });
  });
}
