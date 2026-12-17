import type { RoomProfile, RoomVisibility } from "#lib/types/db_raw_types.js";

/** Whether the viewer may change timetables in the room: anyone in a public-edit room, else editors and the owner. */
export function canEditRoom(
  visibility: RoomVisibility,
  members: readonly RoomProfile[],
  userId: string | undefined,
): boolean {
  if (visibility === "publicEdit") return true;
  const role = members.find((m) => m.userId === userId)?.role;
  return role === "owner" || role === "editor";
}
