# Self-hosting the backend

The backend no longer needs Supabase. Everything lives on our server:

| What | Where |
|---|---|
| Database | SQLite, `<DataDirectory>/mod-together.db` (WAL mode) |
| Users / auth | ASP.NET Core Identity tables in the same database |
| Avatars | `<DataDirectory>/avatars/<userId>/avatar.webp`, served at `/avatars/...` |
| Data Protection keys (email + reset links) | `<DataDirectory>/keys` |
| Nightly snapshots (14 kept) | `<DataDirectory>/backups` |

Migrations run automatically on startup. A `pre-migrate` snapshot is taken first whenever there are pending migrations.

## Configuration

Set these as environment variables on the server (double underscore = nesting).

| Variable | Required | Example |
|---|---|---|
| `App__DataDirectory` | yes | `/var/lib/mod-tgt` |
| `App__PublicApiUrl` | yes | the backend's public URL, same value as the frontend's `PUBLIC_DB_LINK` |
| `App__FrontendUrl` | defaults to `https://mods-tgt.com` | |
| `Jwt__SigningKey` | yes, 32+ bytes | `openssl rand -base64 48` |
| `Smtp__Host` | yes in prod | `smtp.resend.com` |
| `Smtp__Port` | default 587 (STARTTLS required; 465 uses implicit TLS) | |
| `Smtp__Username` / `Smtp__Password` | provider credentials | |
| `Smtp__FromAddress` | yes in prod | `noreply@mods-tgt.com` |
| `App__AuthRequestsPerMinute` | default 20 per IP for sign-in, register and reset; session refresh allows 30 times as many, since many students can share one IP | |
| `App__AuthEmailCooldownSeconds` | default 60 per address and email type | |

`App__DataDirectory` **must not** be inside the deploy path. `deploy.yml` uses `rsync --delete`, which would wipe it.

In Production the app refuses to start without `Smtp__Host` and `Smtp__FromAddress`. In Development it writes emails to the log instead of sending them. For the sender domain, add the provider's SPF and DKIM records plus a DMARC record, or mail lands in spam.

Changing `Jwt__SigningKey` logs everyone out. Deleting `keys/` invalidates every unused confirmation and reset link.

## systemd

Secrets go in `/etc/mod-tgt.env`, outside the deploy path (root-owned, `chmod 600`). Keep whatever `ASPNETCORE_URLS` the service already uses, because the reverse proxy points at it.

```
ASPNETCORE_ENVIRONMENT=Production
App__DataDirectory=/var/lib/mod-tgt
App__PublicApiUrl=https://<backend host>
Jwt__SigningKey=<openssl rand -base64 48>
Smtp__Host=smtp.resend.com
Smtp__Port=587
Smtp__Username=resend
Smtp__Password=<Resend API key>
Smtp__FromAddress=noreply@mods-tgt.com
```

Attach it with a drop-in (`sudo systemctl edit mod-tgt`) instead of editing the unit:

```ini
[Service]
EnvironmentFile=/etc/mod-tgt.env
StateDirectory=mod-tgt
StateDirectoryMode=0700
```

`StateDirectory=mod-tgt` makes systemd create `/var/lib/mod-tgt`, owned by the service's `User=`, whenever the service starts.

The unit must also have `WorkingDirectory=` set to the deploy path. `appsettings.json` is read from the working directory, and without it the app stops at startup with `App:FrontendUrl must be set`. If `systemctl cat mod-tgt` shows no `WorkingDirectory=`, add one to the drop-in.

Optional hardening, once everything works. Add these lines one restart at a time and check the logs after each:

```ini
NoNewPrivileges=yes
PrivateTmp=yes
ProtectSystem=strict
```

With `ProtectSystem=strict` the state directory is the only writable path, which is all the app needs.

## Reverse proxy and client IPs

The login/register/reset rate limit is per client IP. The app trusts `X-Forwarded-For` only from a proxy on the same machine (loopback).

- nginx on the box: send `proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;` and `X-Forwarded-Proto`.
- Cloudflare proxying the API: every request otherwise appears to come from a Cloudflare edge IP, and all users share one bucket. In nginx, use `real_ip_header CF-Connecting-IP;` with `set_real_ip_from` for Cloudflare's published ranges (https://www.cloudflare.com/ips/), then forward `$remote_addr` as `X-Forwarded-For`.

## Auth behaviour worth knowing

- There is no per-account lockout, the same as Supabase: anyone who knows an email could otherwise keep its owner locked out. Brute force is limited by the per-IP rate limit.
- If an email is registered again before it is confirmed, neither password is kept. Earlier links stop working and the inbox gets a "choose a password" link, so whoever owns the inbox ends up owning the account.
- The refresh token is only ever sent as an HttpOnly, Secure, `SameSite=Strict` cookie (`mt_refresh`, path `/auth`). This relies on the site and the API sharing a registrable domain (`mods-tgt.com` and `api.mods-tgt.com`); a frontend on another domain, such as a `*.workers.dev` preview, can log in but cannot refresh.
- A refresh token that was just rotated is still accepted for 10 seconds (`Jwt__RefreshTokenReuseSeconds`), so tabs refreshing at the same time don't log each other out. Replaying it after that revokes the whole session.

## Off-site backups

Nightly snapshots sit on the same disk as the database. Copy `backups/` somewhere else, for example a cron job with `rclone copy /var/lib/mod-tgt/backups r2:mod-tgt-backups`. For continuous replication, use [Litestream](https://litestream.io) on `mod-together.db` (0.5+ config uses a single `replica:` block per db).

To restore: stop the service, copy a snapshot over `mod-together.db`, delete any `mod-together.db-wal` / `-shm`, then start the service.

## Moving off Supabase (one-off)

`deploy.yml` deploys and restarts the backend on every push to `prod/**`. The new build refuses to start without its configuration, so **the server has to be ready before anything is pushed to a prod branch**. Users who sign up on Supabase after the export are lost, so the service is stopped while data moves (about 15 to 20 minutes).

### 1. Before the day

1. **Look at the current service.** On the server, run `systemctl cat mod-tgt` and note:
   - `User=` (the service user; root if missing);
   - the deploy path (`WorkingDirectory=` / `ExecStart=`);
   - where the `Supabase__*` and `ConnectionStrings__*` values are set;
   - `ASPNETCORE_URLS`.

   Also run `dotnet --list-runtimes`. It should list `Microsoft.AspNetCore.App 10.0.x`; if the patch number is old, update the runtime through the package manager, since it carries security fixes.
2. **Make sure Supabase is running.** If the project has been paused, click *Restore project* in the Supabase dashboard; the export needs it.
3. **Set up email.** Create a [Resend](https://resend.com) account and add the domain `mods-tgt.com`. Add the DNS records it lists in Cloudflare, plus a `_dmarc` TXT record `v=DMARC1; p=none;`, and wait until Resend shows the domain as verified. Then create an API key with sending access.
4. **Merge the branch.** Merge `feat/frontend-fixes` (which includes `feat/self-host-sqlite`) into `main` through a PR so CI runs. The frontend and backend must go out together, because the frontend now refreshes sessions through the backend's cookie. Don't push to `prod/**` yet.

### 2. Prepare the server (no downtime)

The old backend keeps running throughout this phase.

1. Write `/etc/mod-tgt.env` as shown under [systemd](#systemd):
   ```
   sudo install -m 600 -o root -g root /dev/null /etc/mod-tgt.env
   sudoedit /etc/mod-tgt.env
   ```
2. Create the data directory now, because the import runs before systemd would create it:
   ```
   sudo install -d -m 700 -o <service user> -g <service user> /var/lib/mod-tgt
   ```
3. Add the drop-in with `sudo systemctl edit mod-tgt`, then run `sudo systemctl daemon-reload`. Don't restart yet: the running process is unaffected.

### 3. Switch (downtime starts)

1. Stop the old backend:
   ```
   sudo systemctl stop mod-tgt
   ```
2. On your laptop, export from Supabase and build the new backend. Run this from the repo root. Credentials are under Supabase dashboard, *Connect*, *Transaction pooler*. Port 6543 is used because 5432 is blocked on some networks and the direct host is IPv6-only.
   ```
   PGHOST=<pooler host> PGPORT=6543 PGUSER=postgres.<ref> PGPASSWORD=<db password> \
   SUPABASE_URL=https://<ref>.supabase.co backend/scripts/export-supabase.sh ./supabase-export
   dotnet publish -c Release backend/Backend.csproj -o ./mod-tgt-build
   scp -r ./supabase-export ./mod-tgt-build <user>@<server>:~/
   ```
   The script prints row counts. They should be at least the last known numbers (48 users, 76 rooms, 87 timetables). The export contains password hashes, so keep it private.
3. On the server, move both folders somewhere the service user can read (your home directory usually isn't), then import as that user. Only these variables are needed; the signing key is a throwaway because nothing is signed.
   ```
   sudo install -d -m 700 -o <service user> /tmp/mod-tgt-migration
   sudo mv ~/supabase-export ~/mod-tgt-build /tmp/mod-tgt-migration/
   sudo chown -R <service user> /tmp/mod-tgt-migration
   cd /tmp && sudo -u <service user> env ASPNETCORE_ENVIRONMENT=Production \
     App__DataDirectory=/var/lib/mod-tgt App__PublicApiUrl=https://<backend host> \
     App__FrontendUrl=https://mods-tgt.com \
     Jwt__SigningKey=import-only-placeholder-key-0123456789 \
     dotnet /tmp/mod-tgt-migration/mod-tgt-build/Backend.dll \
     import-supabase /tmp/mod-tgt-migration/supabase-export
   ```
   It prints `Imported ImportSummary { Users = …, Profiles = …, … }`; the numbers must match the export. If it fails, nothing was written; fix the problem and run it again.
4. Deploy: push `main` to a new `prod/...` branch. CI tests, deploys and restarts `mod-tgt`.
5. Watch it come up:
   ```
   journalctl -u mod-tgt -f
   ```
   Then check `curl https://<backend host>/health`.

### 4. Verify (downtime ends)

- Log in with an existing account. Old passwords work and are re-hashed on first login.
- An existing avatar shows.
- Join a room, and edits sync between two browsers.
- Register a new account, and the confirmation email arrives and works.
- *Forgot password* works end to end.

Everyone is logged out once, because Supabase tokens are no longer accepted. Reset links Supabase sent earlier no longer work.

### 5. Afterwards

- Delete `/tmp/mod-tgt-migration` on the server (`sudo rm -r /tmp/mod-tgt-migration`), and `./supabase-export` and `./mod-tgt-build` on your laptop.
- Remove the old `Supabase__*` and `ConnectionStrings__*` values from the unit, then run `daemon-reload` and restart.
- Set up [off-site backups](#off-site-backups).
- Keep the Supabase project for a few weeks as a fallback, then delete it.

**Rollback**, only before real users have signed up on the new backend:

1. Push the previous commit (`96e067e`) to a `prod/...` branch.
2. Remove the drop-in (`sudo systemctl revert mod-tgt`).
3. Restart the service.

Supabase still has the old data.
