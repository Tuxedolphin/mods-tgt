export interface TimeRange {
  /** Minutes from midnight. */
  start: number;
  end: number;
}

export interface Placement<T> {
  item: T;
  /** Zero-based column within the item's cluster. */
  column: number;
  /** Columns in the cluster; every item in a cluster shares this width unit. */
  columns: number;
  /** Columns the item covers, widened into free neighbours on its right. */
  span: number;
}

/**
 * Lays out one day of lessons side by side the way calendar week views do. Lessons that overlap,
 * directly or through a chain of other lessons, form a cluster that shares one column count;
 * each lesson takes the first column that is free when it starts, then widens to the right
 * while the next column has nothing at the same time.
 */
export function layoutDay<T>(
  items: readonly T[],
  rangeOf: (item: T) => TimeRange,
): Placement<T>[] {
  // Longer lessons first among equal starts, so they settle in the leftmost columns
  const sorted = items
    .map((item) => ({ item, ...rangeOf(item) }))
    .sort((a, b) => a.start - b.start || b.end - b.start - (a.end - a.start));

  type Placed = (typeof sorted)[number] & { column: number };
  const result: Placement<T>[] = [];
  let cluster: Placed[] = [];
  let columnEnds: number[] = [];
  let clusterEnd = -Infinity;

  const closeCluster = () => {
    const columns = columnEnds.length;
    for (const lesson of cluster) {
      let span = 1;
      while (
        lesson.column + span < columns &&
        !cluster.some(
          (other) =>
            other.column === lesson.column + span &&
            other.start < lesson.end &&
            lesson.start < other.end,
        )
      ) {
        span++;
      }
      result.push({ item: lesson.item, column: lesson.column, columns, span });
    }
    cluster = [];
    columnEnds = [];
    clusterEnd = -Infinity;
  };

  for (const lesson of sorted) {
    if (lesson.start >= clusterEnd) closeCluster();

    let column = columnEnds.findIndex((end) => end <= lesson.start);
    if (column === -1) {
      column = columnEnds.length;
      columnEnds.push(lesson.end);
    } else {
      columnEnds[column] = lesson.end;
    }

    cluster.push({ ...lesson, column });
    clusterEnd = Math.max(clusterEnd, lesson.end);
  }
  closeCluster();

  return result;
}
