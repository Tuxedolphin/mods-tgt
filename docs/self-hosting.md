# Self-hosting the backend

Everything lives on our server:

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

- There is no per-account lockout: anyone who knows an email could otherwise keep its owner locked out. Brute force is limited by the per-IP rate limit.
- If an email is registered again before it is confirmed, neither password is kept. Earlier links stop working and the inbox gets a "choose a password" link, so whoever owns the inbox ends up owning the account.
- The refresh token is only ever sent as an HttpOnly, Secure, `SameSite=Strict` cookie (`mt_refresh`, path `/auth`). This relies on the site and the API sharing a registrable domain (`mods-tgt.com` and `api.mods-tgt.com`); a frontend on another domain, such as a `*.workers.dev` preview, can log in but cannot refresh.
- A refresh token that was just rotated is still accepted for 10 seconds (`Jwt__RefreshTokenReuseSeconds`), so tabs refreshing at the same time don't log each other out. Replaying it after that revokes the whole session.

## Off-site backups

Nightly snapshots sit on the same disk as the database. Copy `backups/` somewhere else, for example a cron job with `rclone copy /var/lib/mod-tgt/backups r2:mod-tgt-backups`. For continuous replication, use [Litestream](https://litestream.io) on `mod-together.db` (0.5+ config uses a single `replica:` block per db).

To restore: stop the service, copy a snapshot over `mod-together.db`, delete any `mod-together.db-wal` / `-shm`, then start the service.
