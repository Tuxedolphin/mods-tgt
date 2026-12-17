import { readFileSync, writeFileSync } from "node:fs";
import * as signalR from "@microsoft/signalr";
import { API_URL } from "../playwright.config";
import { setTimeout as sleep } from "node:timers/promises";
import { api, PASSWORD, STATE_FILE, type E2EState } from "./support";

const LOG_FILE = "e2e/.data/backend.log";

/** The development backend logs emails instead of sending them; read the link from there. */
async function confirmationLink(email: string): Promise<string> {
  for (let attempt = 0; attempt < 50; attempt++) {
    const log = readFileSync(LOG_FILE, "utf8");
    const at = log.lastIndexOf(email);
    const match =
      at === -1
        ? null
        : log.slice(at).match(/https?:\/\/\S+\/auth\/confirm-email\S+/);
    if (match) return match[0];
    await sleep(200);
  }
  throw new Error(`No confirmation email for ${email} in ${LOG_FILE}`);
}

async function createUser(name: string) {
  const email = `${name}-${Date.now()}@example.com`;
  await api("/auth/register", {
    method: "POST",
    body: JSON.stringify({ email, password: PASSWORD }),
  });
  const confirm = await fetch(await confirmationLink(email), {
    redirect: "manual",
  });
  const location = confirm.headers.get("location") ?? "";
  if (!location.includes("success_message"))
    throw new Error(`Confirming ${email} failed: ${location}`);

  const { accessToken } = await api<{ accessToken: string }>("/auth/login", {
    method: "POST",
    body: JSON.stringify({ email, password: PASSWORD }),
  });
  const handle = `${name}${Date.now() % 100000}`;
  await api(
    "/profile/me",
    {
      method: "PUT",
      body: JSON.stringify({ username: `E2E ${name}`, handle }),
    },
    accessToken,
  );
  await api(
    "/profile/me/customisation",
    {
      method: "PUT",
      body: JSON.stringify({
        colour: "bg-emerald-400",
        defaultTheme: "winter",
      }),
    },
    accessToken,
  );
  return { email, handle, accessToken };
}

async function inRoom(
  accessToken: string,
  roomId: string,
  act: (hub: signalR.HubConnection) => Promise<unknown>,
) {
  const hub = new signalR.HubConnectionBuilder()
    .withUrl(`${API_URL}/hubs/room`, { accessTokenFactory: () => accessToken })
    .build();
  await hub.start();
  try {
    await hub.invoke("CreateOrJoinRoom", roomId);
    await act(hub);
  } finally {
    await hub.stop();
  }
}

export default async function globalSetup() {
  const owner = await createUser("owner");
  const crowded = JSON.parse(
    readFileSync("e2e/fixtures/crowded-monday.json", "utf8"),
  );
  const timetable = (name: string, metaData: unknown[]) =>
    api<{ id: string }>(
      "/timetable",
      {
        method: "POST",
        body: JSON.stringify({
          name,
          semester: 1,
          academicYear: "2026-2027",
          metaData,
        }),
      },
      owner.accessToken,
    );

  const sharedLecture = {
    moduleCode: "MA1521",
    lessonType: "Lecture",
    lessonNo: "1",
    colour: "bg-emerald-400",
  };
  const shared = await timetable("Study group", [sharedLecture]);
  await inRoom(owner.accessToken, shared.id, (hub) =>
    hub.invoke("UpdateRoomVisibility", shared.id, "publicEdit"),
  );
  // A second person taking the same lecture, so the planner has a class to share
  const friend = await createUser("friend");
  await inRoom(friend.accessToken, shared.id, (hub) =>
    hub.invoke("CreateTimetable", {
      name: "Study group",
      semester: 1,
      academicYear: "2026-2027",
      metaData: [{ ...sharedLecture, colour: "bg-sky-400" }],
    }),
  );

  const lesson = (
    moduleCode: string,
    lessonType: string,
    lessonNo: string,
  ) => ({
    moduleCode,
    lessonType,
    lessonNo,
    colour: "bg-emerald-400",
  });
  const fit = await timetable("Better fit", [
    lesson("CS2100", "Tutorial", "29"),
    lesson("CS2100", "Laboratory", "05"),
    lesson("CS2040S", "Laboratory", "02"),
    lesson("CS2040S", "Lecture", "1"),
  ]);
  await inRoom(owner.accessToken, fit.id, (hub) =>
    hub.invoke("UpdateRoomVisibility", fit.id, "publicEdit"),
  );
  await inRoom(friend.accessToken, fit.id, (hub) =>
    hub.invoke("CreateTimetable", {
      name: "Better fit",
      semester: 1,
      academicYear: "2026-2027",
      metaData: [
        lesson("CS2100", "Tutorial", "19"),
        lesson("CS2100", "Laboratory", "40"),
        lesson("CS2040S", "Laboratory", "10"),
      ],
    }),
  );

  const state: E2EState = {
    owner: { email: owner.email, handle: owner.handle },
    crowdedId: (await timetable("Crowded Monday", crowded)).id,
    spareId: (await timetable("Spare", [])).id,
    sharedId: shared.id,
    friend: { email: friend.email },
    fitId: fit.id,
  };
  writeFileSync(STATE_FILE, JSON.stringify(state));
}
