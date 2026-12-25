import { untrack } from "svelte";
import type { Result } from "ts-results-es";
import type { TimetableOverviewResponse } from "#lib/types/db_raw_types.js";
import { timetableListVersion } from "./shared.svelte";

/**
 * A timetable list that reloads whenever refreshTimetableLists() is called. Call from a component's
 * script. The items stay in place while it reloads, so focus returned by a dialog isn't lost, and a
 * slower reply to an older load never replaces a newer one.
 */
export function timetableList(
  fetch: () => Promise<Result<TimetableOverviewResponse[], string>>,
) {
  // Only ever replaced whole, so there's no need to track every class inside
  let items = $state.raw<TimetableOverviewResponse[]>([]);
  let loaded = $state(false);
  let error = $state("");
  let latest = 0;

  async function load() {
    const ticket = ++latest;
    const result = await fetch();
    if (ticket !== latest) return;
    if (result.isErr()) {
      error = result.error;
    } else {
      error = "";
      items = result.value;
    }
    loaded = true;
  }

  $effect(() =>
    timetableListVersion.subscribe(() => untrack(() => void load())),
  );
  return {
    get items() {
      return items;
    },
    get loaded() {
      return loaded;
    },
    get error() {
      return error;
    },
  };
}
