#!/usr/bin/env bash
# Usage: PGHOST=... PGPORT=6543 PGUSER=... PGPASSWORD=... SUPABASE_URL=https://<ref>.supabase.co ./export-supabase.sh <out-dir>
set -euo pipefail

out="${1:?output directory required}"
# psql's \copy takes the path inside single quotes
if [[ "$out" == *"'"* ]]; then
  echo "output directory must not contain a single quote" >&2
  exit 1
fi

umask 077
mkdir -p "$out/avatars"
chmod 700 "$out"

export PGDATABASE="${PGDATABASE:-postgres}" PGSSLMODE="${PGSSLMODE:-require}" PGTZ=UTC

psql -v ON_ERROR_STOP=1 -q <<SQL
\copy (SELECT id, email, encrypted_password, email_confirmed_at, created_at, deleted_at FROM auth.users ORDER BY created_at) TO '$out/users.csv' CSV HEADER
\copy (SELECT "Id", "Username", "Handle", "AvatarUpdatedAt", "Colour", "DefaultTheme" FROM public."Profiles") TO '$out/Profiles.csv' CSV HEADER
\copy (SELECT "Id", "Visibility" FROM public."Rooms") TO '$out/Rooms.csv' CSV HEADER
\copy (SELECT "Id", "UserId", "Name", "Semester", "AcademicYear", "MetaData", "CreatedAt", "OriginalTimetableId", "RoomId" FROM public."TimeTables") TO '$out/TimeTables.csv' CSV HEADER
\copy (SELECT "RoomId", "UserId", "Role" FROM public."RoomMembers") TO '$out/RoomMembers.csv' CSV HEADER
SQL

psql -Atc 'SELECT "Id" FROM public."Profiles" WHERE "AvatarUpdatedAt" IS NOT NULL' | while read -r id; do
  mkdir -p "$out/avatars/$id"
  curl -fsS -o "$out/avatars/$id/avatar.webp" "$SUPABASE_URL/storage/v1/object/public/avatars/$id/avatar.webp" \
    || echo "warning: avatar for $id could not be downloaded" >&2
done

wc -l "$out"/*.csv
