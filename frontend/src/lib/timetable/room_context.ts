import { createContext } from "svelte";

/** What every part of an open planner needs to agree on, worked out once by the page. */
export interface RoomView {
  /** Whether the viewer may change timetables in this room. */
  readonly canEdit: boolean;
  /** One colour per module across the room, shared by the grid and the module lists. */
  readonly colours: ReadonlyMap<string, string>;
}

export const [getRoomView, setRoomView] = createContext<RoomView>();
