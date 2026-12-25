# mod-together

A full-stack web app with a SvelteKit frontend (deployed on Cloudflare Workers) and an ASP.NET Core backend backed by SQLite. The live app can be viewed [here](https://mods-tgt.com).

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) + [pnpm](https://pnpm.io/) (`npm i -g pnpm`)

---

## Setup

### Backend

```shell
cd backend
dotnet run
```

No setup is needed for development. The database, avatars and keys go in `backend/local-data/` (git-ignored), migrations run on startup, and emails (confirmation, password reset) are written to the console log instead of being sent.

The dev server runs at `http://localhost:5233`. Scalar API docs are available at `/scalar` in Development.

For production configuration and server setup, see [docs/self-hosting.md](docs/self-hosting.md).

---

### Frontend

**1. Install dependencies**

```shell
cd frontend
pnpm install
```

**2. Configure environment**

```shell
cp .env.example .env
```

`PUBLIC_DB_LINK` is the backend URL (`http://localhost:5233` in development). The other two values only appear in the footer; CI sets them from the release version and commit.

**3. Run**

```shell
pnpm dev
```

Frontend runs at `http://localhost:5173`.

**Where things live** (in `frontend/src/lib/`)

| Path                                    | What it holds                                                                                                                                                                         |
| --------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `timetable/week.ts`                     | Turns everyone's timetables into grid lessons: merges shared classes, groups the classes to pick from by time, and holds sizing constants                                             |
| `timetable/layout.ts`                   | Places clashing lessons side by side within a day                                                                                                                                     |
| `timetable/clashes.ts`                  | Finds classes and exams of one person's that are on at the same time, going by the weeks NUSMods lists                                                                                |
| `timetable/slots.ts`                    | Names one weekly meeting of a class, as stored for the meetings a TA teaches; the optimiser makes the same text                                                                       |
| `timetable/modules.ts`                  | Adding, removing, switching and teaching (TA) classes, the MC total, and `saveModules`, the one path that sends edits to the room                                                     |
| `timetable/kept_times.ts`               | Times the whole room keeps free (lunch, study, a day off) and which classes run into them                                                                                             |
| `timetable/better_fit.ts`               | Previewing, applying and undoing a suggestion from the optimiser; applying goes through `saveModules` like any other edit                                                             |
| `timetable/focus.ts`                    | With Focus on set to Me, gathers classes the viewer isn't in into one list wherever three or more meet at once                                                                        |
| `timetable/room_context.ts`             | What the open planner works out once (whether you can edit, module colours) for the components inside it                                                                              |
| `stores/roomHub.ts`                     | The SignalR connection to a room: live edits, members and presence                                                                                                                    |
| `stores/toasts.ts`                      | Notifications. Errors stay until dismissed; others pause while hovered and can carry an action such as Undo                                                                           |
| `shared/`                               | App-wide state (the signed-in profile, the open timetable) and `timetableList`, which reloads when `refreshTimetableLists()` is called                                                |
| `utils/fetch_from_cache.ts`             | NUSMods data, kept for a day in Cache Storage                                                                                                                                         |
| `utils/module_search.ts`                | Ranked module search                                                                                                                                                                  |
| `theme/`                                | Applies the saved theme, including "Match my device"                                                                                                                                  |
| `components/Profile/PersonBlob.svelte`  | The blob that stands for someone without a photo; its shape and face come from their user ID, its colour from their profile unless a friend has it too. `BlobHuddle` lines several up |
| `components/Timetable/PaperWeek.svelte` | A timetable drawn small for Home and Shared with me, as the sheet in the logo held up by the people in it                                                                             |
| `components/SegmentedControl.svelte`    | One choice out of a few, such as Colour by or the phone's day picker                                                                                                                  |

The app's look comes from its logo and lives in `frontend/src/routes/layout.css`: the `modstgt` and `modstgt-night`
themes, the palette behind people's and modules' colours, and the four button roles.

**Finding a better fit** (in `backend/Services/Optimiser/`)

`OptimiserService` gathers an open room's timetables, kept times and preferences, and `SolverModelBuilder` picks a class
for every lesson with [OR-Tools' CP-SAT solver](https://developers.google.com/optimization/cp/cp_solver). Clashes, kept
times and days off are heavy penalties rather than rules, so there is always an answer, and it lists what it couldn't
avoid. Classes someone skips are left out of the search altogether. The server only suggests; the planner applies a
suggestion as ordinary edits. One search runs at a time, for at most about six seconds. Set `NusMods__BaseUrl` to read
module data from somewhere other than the live API.

---

## Checks and tests

Backend, from the repo root:

```shell
dotnet test backend.tests
```

Frontend, from `frontend/`:

| Command          | What it runs                                                      |
| ---------------- | ----------------------------------------------------------------- |
| `pnpm check`     | Type checking (`svelte-check`)                                    |
| `pnpm lint`      | oxlint and Prettier                                               |
| `pnpm format`    | Prettier and oxlint fixes                                         |
| `pnpm test:unit` | Vitest unit and component tests (component tests run in Chromium) |
| `pnpm test:e2e`  | Playwright end-to-end tests                                       |

The end-to-end tests start their own backend on port 5299 (with a throwaway database in `frontend/e2e/.data`) and frontend on port 4199, so they don't touch your dev servers or data. NUSMods responses come from `frontend/e2e/fixtures`. Run `pnpm exec playwright install chromium` once before the first run.

API requests for [Bruno](https://www.usebruno.com) are in `bruno-workspace/`.

---

## Health Check

```
GET /health
```

Returns `200` when the backend can reach its database and `503` when it cannot.
