import { HubConnectionState } from "@microsoft/signalr";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { RoomHandlers } from "./roomHub";

/** Stands in for a SignalR connection whose start and reconnect the test finishes by hand. */
class FakeConnection {
  state = HubConnectionState.Disconnected;
  starts = 0;
  finishStart = () => {};
  reconnected = () => {};
  closed = () => {};

  start() {
    this.starts++;
    this.state = HubConnectionState.Connecting;
    return new Promise<void>((done) => {
      this.finishStart = () => {
        this.state = HubConnectionState.Connected;
        done();
      };
    });
  }

  invoke = vi.fn(async (_method: string, roomId: string) => {
    if (this.state !== HubConnectionState.Connected) {
      throw new Error(
        "Cannot send data if the connection is not in the 'Connected' State.",
      );
    }
    return { roomId };
  });

  on() {}
  onreconnecting() {}
  onreconnected(callback: () => void) {
    this.reconnected = callback;
  }
  onclose(callback: () => void) {
    this.closed = callback;
  }
  async stop() {}
}

let fake: FakeConnection;

/** Lets every pending callback run, as if the network were slow. */
const settle = () => new Promise((done) => setTimeout(done, 0));

vi.mock("@microsoft/signalr", async (original) => {
  const actual = await original<typeof import("@microsoft/signalr")>();
  class Builder {
    withUrl() {
      return this;
    }
    configureLogging() {
      return this;
    }
    withAutomaticReconnect() {
      return this;
    }
    build() {
      return fake;
    }
  }
  return { ...actual, HubConnectionBuilder: Builder };
});
vi.mock("$app/navigation", () => ({ goto: vi.fn() }));
vi.mock("$app/paths", () => ({ resolve: (path: string) => path }));
vi.mock("$env/static/public", () => ({ PUBLIC_DB_LINK: "http://api.test/" }));
vi.mock("$lib/auth/session", async () => {
  const { writable } = await import("svelte/store");
  return {
    getAccessToken: async () => "token",
    refreshSession: async () => true,
    session: writable("signed-in"),
  };
});
vi.mock("$lib/shared/shared.svelte", () => ({ clearUserData: vi.fn() }));
vi.mock("$lib/stores/toasts", () => ({ notify: { error: vi.fn() } }));

const handlers = (): RoomHandlers => ({
  onRoomInformation: vi.fn(),
  onTimetables: vi.fn(),
  onMembers: vi.fn(),
  onVisibility: vi.fn(),
  onRemoved: vi.fn(),
  onJoinFailed: vi.fn(),
});

async function freshHub() {
  vi.resetModules();
  fake = new FakeConnection();
  return (await import("./roomHub")).roomHub;
}

describe("roomHub.join", () => {
  beforeEach(() => vi.clearAllMocks());

  it("waits for a connection that is still starting", async () => {
    const hub = await freshHub();
    const first = hub.join("room-a", handlers());
    const second = hub.join("room-b", handlers());
    await settle();

    fake.finishStart();

    await expect(first).resolves.toEqual({ roomId: "room-a" });
    await expect(second).resolves.toEqual({ roomId: "room-b" });
    expect(fake.starts).toBe(1);
  });

  it("waits for a reconnect to finish before joining", async () => {
    const hub = await freshHub();
    const opening = hub.join("room-a", handlers());
    await settle();
    fake.finishStart();
    await opening;

    fake.state = HubConnectionState.Reconnecting;
    const joining = hub.join("room-b", handlers());
    await settle();
    expect(fake.invoke).toHaveBeenCalledTimes(1);

    fake.state = HubConnectionState.Connected;
    fake.reconnected();

    await expect(joining).resolves.toEqual({ roomId: "room-b" });
  });
});
