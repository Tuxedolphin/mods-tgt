import { readFileSync, writeFileSync } from "node:fs";
import * as signalR from "@microsoft/signalr";
import { API_URL } from "../playwright.config";
import {
  api,
  confirmationLink,
  PASSWORD,
  STATE_FILE,
  type E2EState,
} from "./support";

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

  // Four people whose Tuesday afternoons run into each other
  const busy = await timetable("Busy room", [
    lesson("CS2103T", "Lecture", "G05"),
    lesson("CS2100", "Tutorial", "33"),
    lesson("CS2030S", "Lecture", "1"),
  ]);
  await inRoom(owner.accessToken, busy.id, (hub) =>
    hub.invoke("UpdateRoomVisibility", busy.id, "publicEdit"),
  );
  const [ava, ben] = await Promise.all([createUser("ava"), createUser("ben")]);
  for (const [person, metaData] of [
    [
      friend,
      [
        lesson("CS2103T", "Lecture", "G05"),
        lesson("IS1108", "Tutorial", "14"),
        lesson("ST2334", "Tutorial", "22"),
      ],
    ],
    [
      ava,
      [
        lesson("CS2103T", "Lecture", "G08"),
        lesson("CS1231S", "Tutorial", "09A"),
        lesson("MA2001", "Lecture", "1"),
      ],
    ],
    [
      ben,
      [
        lesson("GEA1000", "Tutorial", "D05"),
        lesson("CS2106", "Lecture", "1"),
        lesson("MA1521", "Lecture", "1"),
      ],
    ],
  ] as const) {
    await inRoom(person.accessToken, busy.id, (hub) =>
      hub.invoke("CreateTimetable", {
        name: "Busy room",
        semester: 1,
        academicYear: "2026-2027",
        metaData,
      }),
    );
  }

  const state: E2EState = {
    owner: { email: owner.email, handle: owner.handle },
    crowdedId: (await timetable("Crowded Monday", crowded)).id,
    spareId: (await timetable("Spare", [])).id,
    sharedId: shared.id,
    friend: { email: friend.email },
    fitId: fit.id,
    busyId: busy.id,
  };
  writeFileSync(STATE_FILE, JSON.stringify(state));
}
