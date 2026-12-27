#!/bin/bash
# Turns FCM push on for notification-service from a Firebase Admin JSON read on stdin.
#
#   From GitHub (workflow "Deploy FCM to VPS"): called by deploy/vps/remote-deploy.sh, the only
#   command the deploy key may run; the JSON arrives through that SSH connection.
#   By hand on the VPS:  bash deploy/fcm/remote.sh install <project-id> < firebase-admin.json
#                        bash deploy/fcm/remote.sh status
#
# install: validates the JSON (deploy/fcm/prepare.py), writes deploy/.secrets/firebase,
# then recreates notification-service only. COMPOSE_FILE in the root .env decides which
# Compose files every command (cron deploy.sh included) uses:
#   - already set and its configuration enables FCM (for example an operator runtime file
#     that also adds a Tailscale model proxy): left untouched;
#   - unset or the repository's compose.yml: pointed at compose.fcm.yml;
#   - any other file with FCM off: refused, because switching would drop that file's services.
# Secret values are never printed.
set -euo pipefail
umask 077

REPO_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
cd "$REPO_DIR"
SECRETS=deploy/.secrets/firebase
LOCK_FILE=${BIZCONNECT_DEPLOY_LOCK:-/tmp/bizconnect-deploy.lock}
FCM_COMPOSE=$REPO_DIR/compose.fcm.yml
MAX_JSON_BYTES=65536
UPLOAD=""   # temporary copy of the received JSON; global so the EXIT trap can always see it
trap '[ -z "$UPLOAD" ] || rm -f "$UPLOAD"' EXIT

log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*"; }
die() { log "ERROR: $*" >&2; exit 1; }

fcm_enabled() {
    local cid
    cid=$(docker compose ps -q notification-service 2>/dev/null | head -n 1)
    [ -n "$cid" ] || return 1
    docker inspect --format '{{json .Config.Entrypoint}}' "$cid" 2>/dev/null | grep -q 'Push__Fcm__Enabled=true'
}

current_compose_file() { # value of COMPOSE_FILE in the root .env, empty when unset or there is no .env
    [ ! -f .env ] || sed -n 's/^COMPOSE_FILE=//p' .env | tail -n 1
}

config_enables_fcm() { # config_enables_fcm FILE: does that Compose configuration turn FCM on?
    COMPOSE_FILE=$1 docker compose config --format json 2>/dev/null | grep -q 'Push__Fcm__Enabled=true'
}

set_compose_file() { # replace or append only the COMPOSE_FILE line of the root .env
    local tmp
    [ -f .env ] || (umask 077; touch .env)
    tmp=$(mktemp .env.XXXXXX)
    grep -v '^COMPOSE_FILE=' .env > "$tmp" || true
    printf 'COMPOSE_FILE=%s\n' "$FCM_COMPOSE" >> "$tmp"
    chmod --reference=.env "$tmp" 2>/dev/null || chmod 600 "$tmp"
    mv "$tmp" .env
}

cmd_install() {
    local project=${1:-}
    [[ $project =~ ^[a-z][a-z0-9-]{4,28}[a-z0-9]$ ]] || die "invalid Firebase project ID"
    mkdir -p deploy/.secrets
    UPLOAD=$(mktemp deploy/.secrets/firebase-upload.XXXXXX)
    head -c "$MAX_JSON_BYTES" > "$UPLOAD"
    [ -s "$UPLOAD" ] || die "no Firebase Admin JSON received on stdin; nothing changed"
    # prepare.py validates before writing; on failure the current files stay untouched.
    python3 deploy/fcm/prepare.py "$SECRETS" --credentials-file "$UPLOAD" --project-id "$project" \
        || die "Firebase credential rejected; nothing changed"
    rm -f "$UPLOAD"; UPLOAD=""
    chmod 700 "$SECRETS"
    chmod 644 "$SECRETS/firebase-admin.json"   # read by the app user through a read-only bind mount

    # Never race the cron updater; it recreates services too.
    exec 9>"$LOCK_FILE"
    flock -w 900 9 || die "deploy.sh is still running after 15 minutes; try again later"

    local current; current=$(current_compose_file)
    if [ -n "$current" ] && config_enables_fcm "$current"; then
        # An operator runtime configuration (for example with a Tailscale model proxy)
        # already enables FCM; switching it to compose.fcm.yml would drop its extra services.
        log "COMPOSE_FILE kept ($(basename "$current")): its configuration already enables FCM"
    elif [ -n "$current" ] && [ "$(basename "$current")" != compose.yml ]; then
        die "COMPOSE_FILE points at $(basename "$current"), which leaves FCM off. Add deploy/compose.fcm.yml to that file by hand; nothing else was changed"
    else
        COMPOSE_FILE=$FCM_COMPOSE docker compose config --quiet || die "compose.fcm.yml is invalid; .env not changed"
        set_compose_file
        log "COMPOSE_FILE now points at compose.fcm.yml (kept by deploy.sh and cron)"
    fi
    timeout --kill-after=30 900 docker compose up -d --pull missing --no-deps --wait notification-service \
        || die "notification-service did not become healthy; see: docker compose logs --tail 100 notification-service"
    fcm_enabled || die "notification-service is running without FCM"
    log "FCM push enabled on notification-service (project $project)"
}

cmd_status() {
    local current; current=$(current_compose_file)
    if [ -z "$current" ]; then
        echo "compose_file=default"
    elif config_enables_fcm "$current"; then
        echo "compose_file=$(basename "$current") (fcm configured)"
    else
        echo "compose_file=$(basename "$current") (fcm not configured)"
    fi
    if [ -s "$SECRETS/firebase-admin.json" ]; then echo "credential=present"; else echo "credential=missing"; fi
    if fcm_enabled; then echo "fcm=enabled"; else echo "fcm=disabled"; fi
}

read -r action argument extra <<< "$*" || true
[ -z "${extra:-}" ] || die "unexpected arguments"
case ${action:-} in
    install) cmd_install "${argument:-}" ;;
    status)  [ -z "${argument:-}" ] || die "unexpected arguments"; cmd_status ;;
    *) die "allowed commands: 'install <firebase-project-id>' (JSON on stdin) or 'status'" ;;
esac
