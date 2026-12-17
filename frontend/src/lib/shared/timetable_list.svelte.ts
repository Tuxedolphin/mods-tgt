import { untrack } from "svelte";
import type { Result } from "ts-results-es";
import type { SharedTimetableSummaryResponse } from "#lib/types/db_raw_types.js";
import { timetableListVersion } from "./shared.svelte";

/**
 * A timetable list that reloads whenever refreshTimetableLists() is called. Call from a component's
 * script. The items stay in place while it reloads, so focus returned by a dialog isn't lost, and a
 * slower reply to an older load never replaces a newer one.
 */
export function timetableList(
  fetch: () => Promise<Result<SharedTimetableSummaryResponse[], string>>,
) {
  const list = $state({
    items: [] as SharedTimetableSummaryResponse[],
    loaded: false,
    error: "",
  });
  let latest = 0;

  async function load() {
    const ticket = ++latest;
    const result = await fetch();
    if (ticket !== latest) return;
    if (result.isErr()) {
      list.error = result.error;
    } else {
      list.error = "";
      list.items = result.value;
    }
    list.loaded = true;
  }

  $effect(() =>
    timetableListVersion.subscribe(() => untrack(() => void load())),
  );
  return list;
}
