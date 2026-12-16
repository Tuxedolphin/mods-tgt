import { readFileSync, writeFileSync } from "node:fs";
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

  const state: E2EState = {
    owner: { email: owner.email, handle: owner.handle },
    crowdedId: (await timetable("Crowded Monday", crowded)).id,
    spareId: (await timetable("Spare", [])).id,
  };
  writeFileSync(STATE_FILE, JSON.stringify(state));
}
