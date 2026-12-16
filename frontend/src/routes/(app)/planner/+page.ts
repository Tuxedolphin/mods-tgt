import { redirect } from "@sveltejs/kit";
import { resolve } from "$app/paths";

// Timetables live at /planner/<id>; the nav already links to the last one opened
export function load() {
  redirect(307, resolve("/(app)/home"));
}
