# mod-together

A full-stack web app with a SvelteKit frontend (deployed on Cloudflare Workers) and an ASP.NET Core backend backed by SQLite. The live app can be viewed [here](https://mods-tgt.com).

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) + [pnpm](https://pnpm.io/) (`npm i -g pnpm`)

---

## Setup

### Backend

**1. Run**

```shell
cd backend
dotnet run
```

No setup is needed for development. The database, avatars and keys go in `backend/local-data/` (git-ignored), migrations run on startup, and emails (confirmation, password reset) are written to the console log instead of being sent.

Dev Server runs at `http://localhost:5233`. Scalar API docs available at `/scalar` in Development.

For production configuration and server setup, see [docs/self-hosting.md](docs/self-hosting.md).

---

### Frontend

**1. Install dependencies**

```shell
cd frontend
pnpm install
```

**2. Configure environment**

Create an `.env` file in the root of `frontend` with the following entry:

```shell
PUBLIC_DB_LINK=http://localhost:5233
```

The `http://localhost:5233` being the Dotnet backend url. In production, this is dynamically replaced with `api.mods-tgt.com`

**3. Run**

```shell
pnpm run dev
```

Frontend runs at `http://localhost:5173`.

**4. Common Errors**

For now, you may sometimes get stuck loading in certain areas of the application due to expired tokens. If you open DevTools you might see a 401 error (Unauthorised). To fix this, clear the site's local storage and refresh the page. 

---

## Health Check

```
GET /health
```

Returns database connectivity status. Use this to verify your connection string is correct after setup.
