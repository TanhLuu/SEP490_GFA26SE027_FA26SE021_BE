#!/bin/bash
# Entry point of the GitHub workflow "Deploy VPS" on the server.
#
#   Over SSH: the forced command of the dedicated key added by deploy/vps/authorize-deploy.sh,
#   so that key can run nothing else; the requested action arrives in SSH_ORIGINAL_COMMAND.
#   By hand:  bash deploy/vps/remote-deploy.sh update
#             bash deploy/vps/remote-deploy.sh restart iam-service,notification-service
#             bash deploy/vps/remote-deploy.sh status
#
# update  : the same run as the 10-minute cron (deploy/deploy.sh update: git pull, pull images,
#           recreate changed backend containers, blue/green switch for gateway and web).
# restart : recreate the listed backend services even when their image did not change.
#           gateway/web slots are refused: use update (blue/green) or deploy.sh rollback.
# status  : active slots, pinned slot images and container health.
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
    flock -w "$LOCK_WAIT" 9 || die "another deploy run still holds the lock after ${LOCK_WAIT}s; try again later"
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

cmd_status() {
    BIZCONNECT_DEPLOY_NO_LOCK=1 bash deploy/deploy.sh status
    echo "running=$(compose ps --status running -q | wc -l)"
    local bad
    bad=$(compose ps -a --format '{{.Service}} {{.Status}}' | grep -Ei 'unhealthy|restarting|exited \([1-9]' || true)
    if [ -n "$bad" ]; then printf 'problem: %s\n' "$bad"; else echo "problems=none"; fi
}

request=${SSH_ORIGINAL_COMMAND:-$*}
read -r action argument extra <<< "$request" || true
[ -z "${extra:-}" ] || die "unexpected arguments"
case ${action:-} in
    update)  [ -z "${argument:-}" ] || die "unexpected arguments"; cmd_update ;;
    restart) cmd_restart "${argument:-}" ;;
    status)  [ -z "${argument:-}" ] || die "unexpected arguments"; cmd_status ;;
    *) die "allowed commands: 'update', 'restart <service[,service...]>' or 'status'" ;;
esac
