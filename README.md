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

---

## Checks and tests

Backend, from the repo root:

```shell
dotnet test backend.tests
```

Frontend, from `frontend/`:

| Command | What it runs |
|---|---|
| `pnpm check` | Type checking (`svelte-check`) |
| `pnpm lint` | oxlint and Prettier |
| `pnpm format` | Prettier and oxlint fixes |
| `pnpm test:unit` | Vitest unit and component tests (component tests run in Chromium) |
| `pnpm test:e2e` | Playwright end-to-end tests |

The end-to-end tests start their own backend on port 5299 (with a throwaway database in `frontend/e2e/.data`) and frontend on port 4199, so they don't touch your dev servers or data. NUSMods responses come from `frontend/e2e/fixtures`. Run `pnpm exec playwright install chromium` once before the first run.

API requests for [Bruno](https://www.usebruno.com) are in `bruno-workspace/`.

---

## Health Check

```
GET /health
```

Returns `200` when the backend can reach its database and `503` when it cannot.
