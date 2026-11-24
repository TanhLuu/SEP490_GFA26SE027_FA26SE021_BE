#!/bin/bash
set -Eeuo pipefail
umask 077
export PGHOST="${PGHOST:-postgres}" PGPORT="${PGPORT:-5432}" PGUSER=postgres
bundle=/snapshot
fail() { echo "Demo restore refused: $*" >&2; exit 1; }
[[ -f "$bundle/format" && $(cat "$bundle/format") == 1 ]] || fail 'missing/unsupported private bundle; see deploy/demo-snapshot/README.md'
snapshot=$(cat "$bundle/snapshot.id")
[[ $snapshot =~ ^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$ ]] || fail 'invalid snapshot ID'
cd "$bundle"
# The bundle is trusted operator input. Verify every payload before touching a DB.
sha256sum --check --strict --status checksums.sha256 || fail 'bundle checksum mismatch'
mkdir -p /restore-state
exec 9>/restore-state/restore.lock
flock -n 9 || fail 'another restore is running'
dbs=(iam platform_tenant company_membership community_event b2b_networking billing_payment notification insights_audit ai)
assets=(company-membership platform-tenant community-event b2b-networking insights-audit push-keys runtime-keys rabbitmq-config)
psqlq() { psql -Xw -v ON_ERROR_STOP=1 -At "$@"; }
marker() {
  local exists
  exists=$(psqlq -d "$1" -c "SELECT to_regclass('bizconnect_snapshot.completed') IS NOT NULL")
  if [[ $exists == t ]]; then psqlq -d "$1" -c 'SELECT snapshot_id FROM bizconnect_snapshot.completed'; fi
}
# All databases/assets are preflighted first, avoiding a half-restore on known conflicts.
for name in "${dbs[@]}"; do
  db=${name}_db; existing=$(marker "$db")
  if [[ -n $existing ]]; then
    [[ $existing == "$snapshot" ]] || fail "$db belongs to a different snapshot"
  else
    psqlq -d "$db" --single-transaction -f /opt/demo/guard.sql >/dev/null 2>/dev/null || fail "$db is nonempty or unavailable"
    [[ -f "$bundle/databases/$db.dump" ]] || fail "missing archive for $db"
    [[ -f "$bundle/databases/$db.sql" ]] || fail "missing SQL seed for $db; use the complete deployment package"
    pg_restore --list "$bundle/databases/$db.dump" >/dev/null || fail "invalid archive for $db"
  fi
done
for name in "${assets[@]}"; do
  root=/assets/$name
  if [[ -f "$root/.snapshot-complete" ]]; then
    [[ $(cat "$root/.snapshot-complete") == "$snapshot" ]] || fail "asset volume $name belongs to another snapshot"
  elif [[ -e "$root/.snapshot-pending" ]]; then
    [[ $(cat "$root/.snapshot-pending") == "$snapshot" ]] || fail "asset volume $name has another pending snapshot"
  else
    [[ -z $(find "$root" -mindepth 1 -maxdepth 1 -print -quit) ]] || fail "asset volume $name is nonempty"
  fi
  # Exporter only accepts regular safe files; also reject unsafe archive entries on import.
  tar -tzf "$bundle/assets/$name.tar.gz" | while IFS= read -r path; do
    [[ $path =~ ^[A-Za-z0-9_./-]+$ && $path != /* && /$path/ != */../* ]] || exit 1
  done || fail "unsafe asset archive $name"
  [[ -z $(tar -tvzf "$bundle/assets/$name.tar.gz" | awk 'substr($0,1,1)!="-" {print}') ]] || fail 'asset archive must contain regular files only'
done
for name in "${dbs[@]}"; do
  db=${name}_db
  if [[ $(marker "$db") == "$snapshot" ]]; then echo "$db: already initialized, preserving current data"; continue; fi
  sql=$(mktemp); log=$(mktemp)
  trap 'rm -f "$sql" "$log"' EXIT
  cp /opt/demo/guard.sql "$sql"
  cat "$bundle/databases/$db.sql" >>"$sql"
  cat /opt/demo/ownership.sql >>"$sql"
  if [[ $db == ai_db ]]; then cat "$bundle/ai-relocation.sql" >>"$sql"; fi
  cat >>"$sql" <<'SQL'
CREATE SCHEMA bizconnect_snapshot AUTHORIZATION postgres;
REVOKE ALL ON SCHEMA bizconnect_snapshot FROM PUBLIC;
CREATE TABLE bizconnect_snapshot.completed(snapshot_id text PRIMARY KEY, completed_at timestamptz NOT NULL DEFAULT now());
INSERT INTO bizconnect_snapshot.completed(snapshot_id) VALUES (:'snapshot_id');
SQL
  # Optional failure injection is exclusively for disposable verification.
  if [[ ${DEMO_TEST_FAIL_DB:-} == "$db" ]]; then echo 'SELECT 1/0;' >>"$sql"; fi
  if ! psql -Xw -d "$db" -v ON_ERROR_STOP=1 -v service_owner="${name}_user" -v snapshot_id="$snapshot" --single-transaction -f "$sql" >"$log" 2>&1; then
    # Do not dump SQL/COPY payload or SMTP credentials into container logs.
    tail -n 2 "$log" | sed -n '/ERROR:/s/.*ERROR:/Restore ERROR:/p' >&2
    fail "$db transaction rolled back; stop writers and retry the same bundle"
  fi
  rm -f "$sql" "$log"; trap - EXIT
  echo "$db: SQL seed imported"
done
for name in "${assets[@]}"; do
  root=/assets/$name
  [[ -f "$root/.snapshot-complete" ]] && continue
  printf '%s\n' "$snapshot" >"$root/.snapshot-pending"
  # Only our dedicated, positively identified pending volume may be retried.
  mkdir -p "$root/files"
  tar -xzf "$bundle/assets/$name.tar.gz" -C "$root/files" --no-same-owner --no-same-permissions
  if [[ $name == rabbitmq-config ]]; then chown -R 999:999 "$root/files"; else chown -R 1654:1654 "$root/files"; fi
  find "$root/files" -type d -exec chmod 700 {} +
  find "$root/files" -type f -exec chmod 600 {} +
  mv "$root/.snapshot-pending" "$root/.snapshot-complete"
  echo "$name: files restored"
done
printf '%s\n' "$snapshot" >/restore-state/completed
echo "Demo snapshot ready: $snapshot"
# Idempotent data repair of the old demo seed, also for snapshots restored before it existed.
# A failure is reported but never blocks the services that wait for this job.
if [[ -f /opt/demo/repair_legacy_data.sh ]]; then
  bash /opt/demo/repair_legacy_data.sh --direct || echo "Legacy demo data repair failed; services start without it." >&2
fi
