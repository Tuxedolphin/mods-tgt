import * as signalR from "@microsoft/signalr";
import { get, writable } from "svelte/store";
import { PUBLIC_DB_LINK } from "$app/env/public";
import { getAccessToken, refreshSession, session } from "#lib/auth/session.js";
import { sendToLogin } from "#lib/shared/shared.svelte.js";
import { notify } from "#lib/stores/toasts.js";
import type {
  KeptTime,
  RoomInformation,
  RoomProfile,
  RoomVisibility,
  TimetableDetailedResponse,
} from "#lib/types/db_raw_types.js";

export type HubStatus =
  "idle" | "connecting" | "connected" | "reconnecting" | "disconnected";

/** Callbacks for the room that is open in the planner. */
export interface RoomHandlers {
  /** Full room state after joining, rejoining after a reconnect, or a resync. */
  onRoomInformation(room: RoomInformation): void;
  onTimetables(timetables: TimetableDetailedResponse[]): void;
  onMembers(members: RoomProfile[]): void;
  onVisibility(visibility: RoomVisibility): void;
  onKeptTimes(keptTimes: KeptTime[]): void;
  /** Someone found a suggestion for everyone, ready to load. */
  onBetterFit(requestedBy: string): void;
  /** The owner removed this user, or made the room private. */
  onRemoved(): void;
  /** Rejoining after a reconnect failed, for example because access was revoked meanwhile. */
  onJoinFailed(message: string): void;
}

const OFFLINE_MESSAGE =
  "You're offline. Changes can't be saved until the connection is back.";

/** The server's reason for a failed hub call, without SignalR's wrapper text. */
export function roomErrorMessage(error: unknown): string {
  const message = error instanceof Error ? error.message : "";
  const reason = message.split("HubException: ")[1];
  if (reason) return reason;
  if (/connection is not in the 'Connected' State/i.test(message)) {
    return OFFLINE_MESSAGE;
  }
  // The negotiation error class isn't exported, so match its message instead
  if (/negotiat|failed to fetch|websocket/i.test(message)) {
    return "Can't reach the server. Check your connection and try again.";
  }
  return "Something went wrong. Please try again.";
}

/** Exported for tests, which need a fresh hub each; the app uses the single `roomHub`. */
export function createRoomHub() {
  const status = writable<HubStatus>("idle");
  let connection: signalR.HubConnection | null = null;
  let stopping = false;
  let roomId: string | null = null;
  let handlers: RoomHandlers | null = null;
  // Shared so a second caller waits for the start in progress instead of using a half-open connection
  let starting: Promise<void> | null = null;
  let reconnectWaiters: (() => void)[] = [];

  /** Resolves once an automatic reconnect has either succeeded or given up. */
  function reconnectSettled() {
    return new Promise<void>((done) => reconnectWaiters.push(done));
  }

  function wakeReconnectWaiters() {
    const waiters = reconnectWaiters;
    reconnectWaiters = [];
    for (const done of waiters) done();
  }

  function build() {
    const built = new signalR.HubConnectionBuilder()
      .withUrl(`${PUBLIC_DB_LINK.replace(/\/?$/, "/")}hubs/room`, {
        // Called before every connection attempt, including reconnects, so it never goes stale
        accessTokenFactory: async () => (await getAccessToken()) ?? "",
        // The server and tunnel both speak WebSockets, so the negotiate round trip only adds latency
        transport: signalR.HttpTransportType.WebSockets,
        skipNegotiation: true,
      })
      .configureLogging(signalR.LogLevel.Error)
      .withAutomaticReconnect()
      .build();

    // Registered before joining so updates sent during the join aren't lost.
    // Bodies return nothing: SignalR treats a returned value as a reply the server never asked for.
    built.on("ReceiveTimetableUpdate", (t: TimetableDetailedResponse[]) => {
      handlers?.onTimetables(t);
    });
    built.on("ReceiveRoomMembersUpdate", (m: RoomProfile[]) => {
      handlers?.onMembers(m);
    });
    built.on("ReceiveRoomVisibilityUpdate", (v: RoomVisibility) => {
      handlers?.onVisibility(v);
    });
    built.on("ReceiveKeptTimesUpdate", (k: KeptTime[]) => {
      handlers?.onKeptTimes(k);
    });
    built.on("ReceiveBetterFit", (requestedBy: string) => {
      handlers?.onBetterFit(requestedBy);
    });
    built.on("RemovedFromRoom", (removedFrom: string) => {
      if (removedFrom !== roomId) return;
      const removed = handlers;
      roomId = null;
      handlers = null;
      removed?.onRemoved();
    });

    built.onreconnecting(() => status.set("reconnecting"));
    // A reconnect is a new connection to the server, so the room has to be joined again
    built.onreconnected(() => {
      status.set("connected");
      wakeReconnectWaiters();
      void rejoin();
    });
    built.onclose(() => {
      status.set(stopping ? "idle" : "disconnected");
      wakeReconnectWaiters();
    });
    return built;
  }

  async function ensureConnected(): Promise<signalR.HubConnection> {
    const hub = (connection ??= build());
    if (hub.state === signalR.HubConnectionState.Reconnecting) {
      await reconnectSettled();
    }
    if (hub.state === signalR.HubConnectionState.Connected) {
      return hub;
    }

    status.set("connecting");
    try {
      if (!starting) {
        const attempt = startOrRetryWithNewToken(hub).finally(() => {
          if (starting === attempt) starting = null;
        });
        starting = attempt;
      }
      await starting;
      status.set("connected");
      return hub;
    } catch (error) {
      status.set("disconnected");
      // Negotiation also fails when offline, so only a lost session counts as logged out
      if (get(session) === "signed-out") {
        await sendToLogin("Your session has expired. Please log in again.");
      }
      throw error;
    }
  }

  async function startOrRetryWithNewToken(hub: signalR.HubConnection) {
    try {
      await hub.start();
    } catch (error) {
      // The server can reject a token that hasn't expired yet, e.g. after a signing key change
      if (
        !/401|unauthorized/i.test(String(error)) ||
        !(await refreshSession())
      ) {
        throw error;
      }
      await hub.start();
    }
  }

  /** Opens a room, leaving any other one. Rejects with a message fit for the user. */
  async function join(
    id: string,
    roomHandlers: RoomHandlers,
  ): Promise<RoomInformation> {
    roomId = id;
    handlers = roomHandlers;
    try {
      const hub = await ensureConnected();
      return await hub.invoke<RoomInformation>("CreateOrJoinRoom", id);
    } catch (error) {
      throw new Error(roomErrorMessage(error), { cause: error });
    }
  }

  async function rejoin() {
    if (!roomId || !handlers) return;
    const current = handlers;
    try {
      current.onRoomInformation(await join(roomId, current));
    } catch (error) {
      current.onJoinFailed((error as Error).message);
    }
  }

  /** Replaces local room state with the server's, undoing any edit it refused. */
  async function resync() {
    if (!roomId || !handlers || !connection) return;
    try {
      handlers.onRoomInformation(
        await connection.invoke<RoomInformation>("GetRoomInformation", roomId),
      );
    } catch {
      // Still offline; the rejoin after reconnecting brings the state back
    }
  }

  /** Calls a hub method. Rejects with a message fit for the user. */
  async function invoke<T>(method: string, ...args: unknown[]): Promise<T> {
    if (connection?.state !== signalR.HubConnectionState.Connected) {
      throw new Error(OFFLINE_MESSAGE);
    }
    try {
      return await connection.invoke<T>(method, ...args);
    } catch (error) {
      throw new Error(roomErrorMessage(error), { cause: error });
    }
  }

  /**
   * Sends an edit the planner has already shown. If the server refuses it, says why and
   * resyncs so the screen matches what was actually saved.
   */
  async function edit(method: string, ...args: unknown[]): Promise<boolean> {
    try {
      // UpdateTimetable answers false when the timetable has left the room
      if ((await invoke<unknown>(method, ...args)) === false) {
        throw new Error("That timetable is no longer in this room.");
      }
      return true;
    } catch (error) {
      notify.error((error as Error).message);
      await resync();
      return false;
    }
  }

  /** Reconnects after the automatic retries gave up, then rejoins the open room. */
  async function reconnect() {
    try {
      await ensureConnected();
      await rejoin();
    } catch (error) {
      notify.error(roomErrorMessage(error));
    }
  }

  async function disconnect() {
    roomId = null;
    handlers = null;
    const closing = connection;
    connection = null;
    starting = null;
    stopping = true;
    try {
      await closing?.stop();
    } finally {
      stopping = false;
      status.set("idle");
    }
  }

  return {
    status: { subscribe: status.subscribe },
    join,
    invoke,
    edit,
    reconnect,
    disconnect,
  };
}

export const roomHub = createRoomHub();
