#!/bin/bash
# Entry point of the GitHub workflow "Deploy VPS" on the server.
#
#   Over SSH: the forced command of the dedicated key added by deploy/vps/authorize-deploy.sh,
#   so that key can run nothing else; the requested action arrives in SSH_ORIGINAL_COMMAND.
#   By hand:  bash deploy/vps/remote-deploy.sh update
#             bash deploy/vps/remote-deploy.sh web
#             bash deploy/vps/remote-deploy.sh restart iam-service,notification-service
#             bash deploy/vps/remote-deploy.sh apk <mobile-commit-sha>
#             bash deploy/vps/remote-deploy.sh status
#
# update  : the same run as the 10-minute cron (deploy/deploy.sh update: git pull, pull images,
#           recreate changed backend containers, blue/green switch for gateway and web).
# web     : update only the web slot under the shared lock.
# restart : recreate the listed backend services even when their image did not change.
#           gateway/web slots are refused: use update (blue/green) or deploy.sh rollback.
# status  : active slots, pinned slot images and container health.
# apk     : deploy only the APK image for the specified Mobile commit. While another
#           deploy owns the lock, accept success only if it already serves that APK.
# Waits (up to 15 minutes) for a running cron update instead of skipping. Prints no secrets.
set -euo pipefail

REPO_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
cd "$REPO_DIR"
LOCK_FILE=${BIZCONNECT_DEPLOY_LOCK:-/tmp/bizconnect-deploy.lock}
LOCK_WAIT=${BIZCONNECT_DEPLOY_LOCK_WAIT:-900}

log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*"; }
die() { log "ERROR: $*" >&2; exit 1; }
compose() { docker compose --project-directory "$REPO_DIR" "$@"; }

take_lock() {
    exec 9>"$LOCK_FILE"
    log "waiting for deployment lock (up to ${LOCK_WAIT}s)"
    flock -w "$LOCK_WAIT" 9 || die "another deploy run still holds the lock after ${LOCK_WAIT}s; try again later"
    log "acquired deployment lock"
}

cmd_update() {
    take_lock
    BIZCONNECT_DEPLOY_NO_LOCK=1 bash deploy/deploy.sh update
}

cmd_restart() {
    local list=${1:-} service known=() requested=()
    [ -n "$list" ] || die "usage: restart <service[,service...]>"
    [[ $list =~ ^[a-z0-9,-]+$ ]] || die "service names may contain only a-z, 0-9, '-' and ','"
    take_lock
    mapfile -t known < <(compose config --services)
    IFS=, read -r -a requested <<< "$list"
    for service in "${requested[@]}"; do
        [ -n "$service" ] || continue
        case $service in
            gateway-blue|gateway-green|web-blue|web-green)
                die "$service is a blue/green slot; use 'update' (switches safely) or 'deploy.sh rollback'" ;;
        esac
        printf '%s\n' "${known[@]}" | grep -qx -- "$service" || die "unknown service: $service"
    done
    log "recreating: $list"
    compose up -d --pull missing --no-deps --force-recreate --wait --wait-timeout 300 "${requested[@]}" \
        || die "a service did not become healthy; see: docker compose logs --tail 100 <service>"
    log "restart complete"
}

apk_matches() {
    local expected=$1 container revision
    container=$(compose ps -q apk) || return 1
    [ -n "$container" ] || return 1
    revision=$(docker inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$container") || return 1
    [ "$revision" = "$expected" ] || return 1
    docker exec "$container" wget -T 10 -q --spider http://127.0.0.1/download/BizConnect.apk
}

cmd_apk() {
    local revision=${1:-} deadline=$((SECONDS + LOCK_WAIT))
    [[ $revision =~ ^[0-9a-f]{40}$ ]] || die "apk requires a full lowercase Mobile commit SHA"
    if apk_matches "$revision"; then
        log "APK $revision is already available"
        return
    fi
    exec 9>"$LOCK_FILE"
    until flock -w 5 9; do
        # The backend/Web updater also updates apk. Do not wait for all its
        # remaining pulls and slot switches once it has deployed our exact APK.
        if apk_matches "$revision"; then
            log "APK $revision became available during another deploy"
            return
        fi
        [ "$SECONDS" -lt "$deadline" ] || die "another deploy still holds the lock; requested APK is not available"
    done
    if apk_matches "$revision"; then
        log "APK $revision is already available"
        return
    fi
    log "pulling APK image for $revision"
    BIZCONNECT_IMAGE_TAG="sha-$revision" timeout --kill-after=15 180 \
        docker compose --project-directory "$REPO_DIR" pull -q apk || die "APK image pull failed"
    BIZCONNECT_IMAGE_TAG="sha-$revision" timeout --kill-after=15 120 \
        docker compose --project-directory "$REPO_DIR" up -d --pull never --no-deps --wait --wait-timeout 60 apk \
        || die "APK container did not start"
    apk_matches "$revision" || die "requested APK revision is not available over HTTP"
    log "APK $revision update complete"
}

# Emit only fixed labels and counts. Never forward raw messages, identifiers or payloads.
audit_counts() {
    awk '
    BEGIN { split("iam-service platform-tenant-service company-membership-service b2b-networking-service", owners, " ") }
    /Insights tenant discovery failed;/ { worker["platform-tenant-service"]++ }
    {
        for (i in owners) {
            owner = owners[i]
            if (index($0, "Audit refresh failed for " owner " ")) {
                refresh[owner]++
                if ($0 ~ / (\(null\)|null)?; retained evidence remains available/) platform[owner]++
            }
            if (index($0, "Insights platform evidence sync failed for " owner ";")) worker[owner]++
            if (index($0, "Insights evidence sync failed for " owner " ")) {
                if ($0 ~ / (\(null\)|null)?; retry on next cycle/) worker[owner]++
                else evidence[owner]++
            }
        }
    }
    END {
        for (i in owners) {
            owner = owners[i]
            printf "audit-sync %s refresh=%d platform_refresh=%d platform_worker=%d evidence_worker=%d\n", owner, refresh[owner], platform[owner], worker[owner], evidence[owner]
        }
    }'
}

# Temporary incident check. Only counters and fixed outcome labels may reach Actions.
ai_admin_counts() {
    awk '/database_unavailable|UndefinedTableError|UndefinedColumnError/ {db++}
         /unhandled_request_error|Exception in ASGI application/ {app++}
         /AI_AUTH_|UNAUTHENTICATED/ {auth++}
         /AI lease failure send/ {sync++}
         /Connection refused|Name or service not known/ {network++}
         END {printf "ai-admin last2h db=%d app=%d auth=%d sync=%d network=%d\n",db,app,auth,sync,network}'
}

ai_admin_status() {
    timeout 12 docker compose --project-directory "$REPO_DIR" logs --no-color --since 2h --tail 20000 ai-service platform-tenant-service 2>/dev/null |
        ai_admin_counts || log "ai-admin counters unavailable"
    # Probe the documented internal route from Platform without credentials or response bodies.
    timeout 6 docker compose --project-directory "$REPO_DIR" exec -T platform-tenant-service bash /run/demo-config/run bash -c '
        case "${AiEntitlement__BaseUrl:-}" in
            http://ai-service:8080|http://ai-service:8080/) ;;
            *) echo "ai-admin route=other_config"; exit ;;
        esac
        exec 3<>/dev/tcp/ai-service/8080 || exit 1
        printf "GET /internal/ai/admin/runtime HTTP/1.1\r\nHost: ai-service\r\nConnection: close\r\n\r\n" >&3
        read -r proto status rest <&3 || exit 1
        [[ "$status" =~ ^[1-5][0-9]{2}$ ]] && echo "ai-admin unauth_http=$status"
    ' 2>/dev/null | grep -Ex 'ai-admin (route=other_config|unauth_http=[1-5][0-9]{2})' || log "ai-admin route unavailable"
    local probe
    probe=$(timeout 20 docker compose --project-directory "$REPO_DIR" exec -T ai-service bash /run/demo-config/run python - 2>/dev/null <<'PY'
import asyncio
from app.core.config import Settings
from app.auth.service_jwt import ServiceJwtVerifier
from app.db.session import Database
from app.features.admin_configuration.runtime import runtime_status
from sqlalchemy import event

async def check():
    settings = Settings()
    verifier = ServiceJwtVerifier.from_settings(settings)
    allowed = "platform-tenant-service" in {s.strip() for s in settings.admin_service_subjects.split(",")}
    print("ai-admin permitted=%d key_present=%d" % (allowed, settings.platform_entitlement_key_id in verifier.keys))
    db = Database(settings.connection_string.get_secret_value())
    @event.listens_for(db.engine.sync_engine, "begin")
    def read_only(conn):
        conn.exec_driver_sql("SET TRANSACTION READ ONLY")
    try:
        result = await runtime_status(db, settings)
        print("ai-admin runtime=" + ("configured" if result["configured"] else "unconfigured"))
    except Exception as exc:
        code = getattr(getattr(exc, "orig", exc), "sqlstate", None)
        print("ai-admin runtime=" + {"42P01":"missing_table", "42703":"missing_column",
              "42501":"permission", "25006":"read_only", "53300":"capacity"}.get(code, "db_error" if code else "app_error"))
    finally:
        await db.engine.dispose()
asyncio.run(check())
PY
    ) || { log "ai-admin probe unavailable"; return 0; }
    printf '%s\n' "$probe" | grep -Ex 'ai-admin (permitted=[01] key_present=[01]|runtime=(configured|unconfigured|missing_table|missing_column|permission|read_only|capacity|db_error|app_error))' || log "ai-admin no result"
}

cmd_status() {
    BIZCONNECT_DEPLOY_NO_LOCK=1 bash deploy/deploy.sh status
    ai_admin_status
    echo "supports_web_only=yes"
    echo "audit-sync failures in last 2h (up to 20000 log lines, current container)"
    timeout 12 docker compose --project-directory "$REPO_DIR" logs --no-color --since 2h --tail 20000 insights-audit-service 2>/dev/null |
        audit_counts || log "audit-sync counts unavailable"
    local ids
    ids=$(compose ps --status running -q)
    if [ -n "$ids" ]; then
        printf '%s\n' "$ids" | xargs docker inspect --format '{{.Name}} {{with .Config.Labels}}{{index . "org.opencontainers.image.revision"}}{{end}} {{.Image}} health={{if .State.Health}}{{.State.Health.Status}} failures={{.State.Health.FailingStreak}}{{else}}n/a{{end}} restarts={{.RestartCount}}'
    fi
    echo "running=$(compose ps --status running -q | wc -l)"
    local bad
    bad=$(compose ps -a --format '{{.Service}} {{.Status}}' | grep -Ei 'unhealthy|health: starting|restarting|exited \([1-9]' || true)
    if [ -n "$bad" ]; then printf 'problem: %s\n' "$bad"; else echo "problems=none"; fi
    # Only diagnostic categories, never raw logs or tenant data.
    if [[ "$bad" == *community-event-service* ]]; then
        compose logs --no-color --since 15m --tail 400 community-event-service 2>/dev/null |
            grep -Eo 'Review mixed event locations|Review non-HTTPS event links|tenant-schemas upgrade|[A-Za-z]+Exception( \(0x80004005\))?(: [0-9A-Z]{5})?:|[0-9]{14}_[A-Za-z]+|health check failed|Out of memory|Connection refused|ck_events_format' |
            sort | uniq -c || true
        # Aggregate the read-only schema report without exposing tenant IDs.
        timeout 25 docker compose --project-directory "$REPO_DIR" exec -T community-event-service \
            bash /run/demo-config/run dotnet BizConnect.CommunityEvent.API.dll tenant-schemas status 2>/dev/null |
            awk '$2 == "READY" && $3 ~ /^[0-9]+\/[0-9]+$/ { counts[$3]++ }
                 END { for (n in counts) print "community migrations=" n, "schemas=" counts[n] }' ||
            log "Community schema status unavailable"
    fi
}

main() {
    local request=${SSH_ORIGINAL_COMMAND:-$*} action argument extra
    read -r action argument extra <<< "$request" || true
    [ -z "${extra:-}" ] || die "unexpected arguments"
    case ${action:-} in
        update)  [ -z "${argument:-}" ] || die "unexpected arguments"; cmd_update ;;
        web)     [ -z "${argument:-}" ] || die "unexpected arguments"
                 take_lock
                 BIZCONNECT_DEPLOY_NO_LOCK=1 bash deploy/deploy.sh web ;;
        restart) cmd_restart "${argument:-}" ;;
        apk) cmd_apk "${argument:-}" ;;
        status)  [ -z "${argument:-}" ] || die "unexpected arguments"; cmd_status ;;
        *) die "allowed commands: 'update', 'web', 'restart <service[,service...]>', 'apk <mobile-commit-sha>' or 'status'" ;;
    esac
}

if [ "${BASH_SOURCE[0]}" = "$0" ]; then main "$@"; fi
