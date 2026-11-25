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
| `App__AuthRequestsPerMinute` | default 20 per IP | |
| `App__AuthEmailCooldownSeconds` | default 60 per address and email type | |

`App__DataDirectory` **must not** be inside the deploy path. `deploy.yml` uses `rsync --delete`, which would wipe it.

In Production the app refuses to start without `Smtp__Host` and `Smtp__FromAddress`. In Development it writes emails to the log instead of sending them. For the sender domain, add the provider's SPF and DKIM records plus a DMARC record, or mail lands in spam.

Changing `Jwt__SigningKey` logs everyone out. Deleting `keys/` invalidates every unused confirmation and reset link.

## systemd

`/etc/mod-tgt.env` (owned by root, `chmod 600`):

```
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:5000
App__DataDirectory=/var/lib/mod-tgt
App__PublicApiUrl=https://api.example.com
Jwt__SigningKey=...
Smtp__Host=...
Smtp__Username=...
Smtp__Password=...
Smtp__FromAddress=noreply@mods-tgt.com
```

Add to the existing `mod-tgt.service`:

```ini
[Service]
User=<service user>
EnvironmentFile=/etc/mod-tgt.env
StateDirectory=mod-tgt
StateDirectoryMode=0700
NoNewPrivileges=yes
ProtectSystem=strict
ProtectHome=read-only
PrivateTmp=yes
```

`StateDirectory=mod-tgt` creates `/var/lib/mod-tgt` owned by the service user. With `ProtectSystem=strict` it is the only writable path, which is all the app needs.

Then run `sudo systemctl daemon-reload && sudo systemctl restart mod-tgt`.

## Reverse proxy and client IPs

The login/register/reset rate limit is per client IP. The app trusts `X-Forwarded-For` only from a proxy on the same machine (loopback).

- nginx on the box: send `proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;` and `X-Forwarded-Proto`.
- Cloudflare proxying the API: every request otherwise appears to come from a Cloudflare edge IP, and all users share one bucket. In nginx, use `real_ip_header CF-Connecting-IP;` with `set_real_ip_from` for Cloudflare's published ranges (https://www.cloudflare.com/ips/), then forward `$remote_addr` as `X-Forwarded-For`.

## Auth behaviour worth knowing

- There is no per-account lockout, the same as Supabase: anyone who knows an email could otherwise keep its owner locked out. Brute force is limited by the per-IP rate limit.
- If an email is registered again before it is confirmed, neither password is kept. Earlier links stop working and the inbox gets a "choose a password" link, so whoever owns the inbox ends up owning the account.
- A refresh token that was just rotated is still accepted for 10 seconds (`Jwt__RefreshTokenReuseSeconds`), so tabs refreshing at the same time don't log each other out. Replaying it after that revokes the whole session.

## Off-site backups

Nightly snapshots sit on the same disk as the database. Copy `backups/` somewhere else, for example a cron job with `rclone copy /var/lib/mod-tgt/backups r2:mod-tgt-backups`. For continuous replication, use [Litestream](https://litestream.io) on `mod-together.db` (0.5+ config uses a single `replica:` block per db).

To restore: stop the service, copy a snapshot over `mod-together.db`, delete any `mod-together.db-wal` / `-shm`, then start the service.

## Moving off Supabase (one-off)

Do this in a quiet window. Anything written to Supabase after the export is lost.

1. Deploy this backend version to the server with the env file above, but don't point the frontend at anything new. The API URL stays the same.
2. Stop the service: `sudo systemctl stop mod-tgt`.
3. Export from any machine with `psql` and `curl`. Use the pooler host on port 6543, because the direct DB host is IPv6-only and port 5432 is blocked on some networks:
   ```
   PGHOST=aws-1-ap-southeast-2.pooler.supabase.com PGPORT=6543 PGUSER=postgres.<ref> PGPASSWORD=... \
   SUPABASE_URL=https://<ref>.supabase.co backend/scripts/export-supabase.sh ./supabase-export
   ```
   The export contains password hashes. Keep it private and delete it once the move is verified.
4. Copy `supabase-export/` to the server and import **as the service user** so file ownership is right:
   ```
   sudo -u <service user> env $(sudo cat /etc/mod-tgt.env | xargs) dotnet <deploy path>/Backend.dll import-supabase /path/to/supabase-export
   ```
   It prints the imported counts and refuses to run if the database already has users.
5. Start the service: `sudo systemctl start mod-tgt`.
6. Check:
   - log in with an existing account (old passwords work, and are re-hashed on first login);
   - an existing avatar loads;
   - register a new account and receive the confirmation email;
   - forgot password works end to end.
7. Everyone is logged out once, because old Supabase tokens are no longer accepted.
8. Leave the Supabase project paused, not deleted, for a few weeks as a fallback. Rolling back after new signups loses those users.

Password reset links sent by Supabase before the move stop working. Users can request a new one.
