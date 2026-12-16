import * as signalR from "@microsoft/signalr";
import { FailedToNegotiateWithServerError } from "@microsoft/signalr/dist/esm/Errors";
import { get, writable } from "svelte/store";
import { goto } from "$app/navigation";
import { resolve } from "$app/paths";
import { PUBLIC_DB_LINK } from "$env/static/public";
import { getAccessToken, session } from "$lib/auth/session";
import {
  clearUserData,
  currentWorkingTimetable,
} from "$lib/shared/shared.svelte";

const createRoomHub = function () {
  const { subscribe, set } = writable<signalR.HubConnection | null>(null);

  let connection: signalR.HubConnection | null = null;

  const connect = async function () {
    connection = new signalR.HubConnectionBuilder()
      .withUrl(`${PUBLIC_DB_LINK}hubs/room`, {
        // Called before every connection attempt, including reconnects, so it never goes stale
        accessTokenFactory: async () => (await getAccessToken()) ?? "",
      })
      .configureLogging(signalR.LogLevel.Error)
      .withAutomaticReconnect()
      .build();

    try {
      await connection.start();
    } catch (e: unknown) {
      // Negotiation also fails when offline, so only a lost session counts as logged out
      if (
        e instanceof FailedToNegotiateWithServerError &&
        get(session) === "signed-out"
      ) {
        clearUserData();
        const tt_id = get(currentWorkingTimetable).timetable_id;
        const message = "Login expired, please login in again";
        goto(
          resolve(
            `/login?error_description=${message}&action=redirect&tt_id=${tt_id}`,
          ),
        );
      }

      throw e;
    }

    set(connection);
  };

  const disconnect = async function () {
    await connection?.stop();
    set(null);
  };

  return { subscribe, connect, disconnect };
};

export const roomHub = createRoomHub();
