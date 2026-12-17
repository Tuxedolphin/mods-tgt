import { createContext } from "svelte";
import type { KeptTime } from "#lib/types/db_raw_types.js";

/** What every part of an open planner needs to agree on, worked out once by the page. */
export interface RoomView {
  /** Whether the viewer may change timetables in this room. */
  readonly canEdit: boolean;
  /** One colour per module across the room, shared by the grid and the module lists. */
  readonly colours: ReadonlyMap<string, string>;
  /** Times everyone wants free of classes. */
  readonly keptTimes: readonly KeptTime[];
}

export const [getRoomView, setRoomView] = createContext<RoomView>();
