#!/bin/bash
# BizConnect VPS updater with blue/green gateway+web (replaces bizconnect-update).
#
#   deploy.sh [update]   pull code/images, update backend the usual way, then switch
#                        gateway/web to the idle slot only when a newer image exists.
#   deploy.sh web        refresh the Web slot only, under the same deployment lock.
#   deploy.sh rollback <gateway|web>
#                        route traffic back to the idle slot (which still runs the
#                        previous image). No container is created or destroyed.
#   deploy.sh status     show the active slot and the pinned image of every slot.
#
# Safety: flock against concurrent runs, slot switches are health-gated by
# deploy/traefik/routing.py (atomic replace + restore on failure), and every failure
# leaves the currently serving slot untouched. Slot images are pinned in the root .env
# (GATEWAY_BLUE_IMAGE, GATEWAY_GREEN_IMAGE, WEB_BLUE_IMAGE, WEB_GREEN_IMAGE), and backend
# updates exclude slot recreation. Manual Compose up may apply configuration changes.
# Secrets are never printed.
set -euo pipefail

REPO_DIR=${BIZCONNECT_REPO_DIR:-$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)}
LOCK_FILE=${BIZCONNECT_DEPLOY_LOCK:-/tmp/bizconnect-deploy.lock}
ENV_FILE=$REPO_DIR/.env
ACTIVE_FILE=/etc/traefik/dynamic/active.yml           # path inside the routing container
PYTHON_IMAGE=${BIZCONNECT_PYTHON_IMAGE:-python:3.12-slim}
# Registry pulls have no built-in deadline; a stalled download (seen with Docker Hub) would
# otherwise hold the lock forever and every later cron run would silently skip.
PULL_TIMEOUT=${BIZCONNECT_PULL_TIMEOUT:-600}

log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*"; }
die() { log "ERROR: $*" >&2; exit 1; }

compose() { docker compose --project-directory "$REPO_DIR" "$@"; }

run_timeout() { # run_timeout SECONDS COMMAND...: exit 124 when the deadline passes
    timeout --kill-after=30 "$1" "${@:2}"
}

pull_images() {
    # Refresh published application tags only. Compose up --pull missing still
    # provisions infrastructure on first boot. Slots have their own guarded pull.
    local services service targets=()
    services=$(compose config --services) || return 1
    while IFS= read -r service; do
        case "$service" in
            *-service|demo-config|demo-restore|ai-model-catalog-init|database-backup|apk)
                targets+=("$service") ;;
        esac
    done <<< "$services"
    [ "${#targets[@]}" -gt 0 ] || return 1
    log "refreshing ${targets[*]}"
    run_timeout "$PULL_TIMEOUT" docker compose --project-directory "$REPO_DIR" pull -q "${targets[@]}"
}

pull_image() { # pull_image IMAGE, bounded by PULL_TIMEOUT
    run_timeout "$PULL_TIMEOUT" docker pull -q "$1" >/dev/null
}

# --- .env pinning: only the four *_IMAGE slot variables are ever touched. ---
pin_get() { # pin_get VAR -> value or empty
    [ -f "$ENV_FILE" ] || return 0
    sed -n "s/^$1=//p" "$ENV_FILE" | tail -n 1
}

pin_set() { # pin_set VAR VALUE: replace the line or append; never touch other lines
    local var=$1 value=$2 tmp
    case $var in
        GATEWAY_BLUE_IMAGE|GATEWAY_GREEN_IMAGE|WEB_BLUE_IMAGE|WEB_GREEN_IMAGE) ;;
        *) die "refusing to write unexpected variable $var" ;;
    esac
    if [ ! -f "$ENV_FILE" ]; then (umask 077; touch "$ENV_FILE"); fi
    tmp=$(mktemp "$ENV_FILE.XXXXXX")
    grep -v "^$var=" "$ENV_FILE" > "$tmp" || true
    printf '%s=%s\n' "$var" "$value" >> "$tmp"
    chmod --reference="$ENV_FILE" "$tmp" 2>/dev/null || chmod 600 "$tmp"
    mv "$tmp" "$ENV_FILE"
    # Exported variables take precedence over .env in Compose.
    export "$var=$value"
}

var_name() { # var_name gateway|web blue|green
    printf '%s_%s_IMAGE' "$(echo "$1" | tr '[:lower:]' '[:upper:]')" "$(echo "$2" | tr '[:lower:]' '[:upper:]')"
}

conf_get() { # environment, then .env, then the included server.conf
    local value; value=${!1:-}
    [ -n "$value" ] || value=$(pin_get "$1")
    [ -n "$value" ] || value=$(sed -n "s/^$1=//p" "$REPO_DIR/deploy/server.conf" | tail -n 1)
    printf '%s' "$value"
}

repo_image() { # repo_image gateway|web -> image reference in tag form
    local registry tag name
    registry=$(conf_get BIZCONNECT_REGISTRY); tag=$(conf_get BIZCONNECT_IMAGE_TAG)
    [ -n "$registry" ] && [ -n "$tag" ] || die "cannot resolve registry/tag from .env or deploy/server.conf"
    case $1 in
        gateway) name=bizconnect-gateway ;;
        web)     name=bizconnect-web ;;
        *) die "unknown component $1" ;;
    esac
    printf '%s/%s:%s' "$registry" "$name" "$tag"
}

digest_ref() { # digest_ref IMAGE -> repo@sha256:... of the local image, empty if unknown
    docker image inspect --format '{{index .RepoDigests 0}}' "$1" 2>/dev/null || true
}

image_id() { docker image inspect --format '{{.Id}}' "$1" 2>/dev/null || true; }

container_image_id() { # container_image_id SERVICE -> image ID of the running container
    local cid
    cid=$(compose ps -q "$1" 2>/dev/null | head -n 1)
    [ -n "$cid" ] || return 0
    docker inspect --format '{{.Image}}' "$cid" 2>/dev/null || true
}

routing_run() { # routing_run <routing.py args...> inside the compose network + dynamic volume
    local project network volume
    project=$(compose config --format json | sed -n 's/^[[:space:]]*"name": "\([a-zA-Z0-9_-]*\)",*$/\1/p' | head -n 1)
    [ -n "$project" ] || die "cannot resolve the effective Compose project name"
    network=${project}_default
    volume=${project}_traefik-dynamic
    docker run --rm --network "$network" \
        -v "$volume":/etc/traefik/dynamic \
        -v "$REPO_DIR/deploy/traefik/routing.py":/opt/routing.py:ro \
        "$PYTHON_IMAGE" python3 /opt/routing.py "$@"
}

freeze_slots() {
    # Resolve the container's actual image ID before pulling mutable tags. Pin both
    # slots, including the rollback target, and never recreate existing slots here.
    local component slot id digest pinned
    for component in gateway web; do
        if [ -n "${1:-}" ] && [ "$component" != "$1" ]; then continue; fi
        for slot in blue green; do
            id=$(container_image_id "$component-$slot")
            [ -n "$id" ] || continue
            digest=$(digest_ref "$id")
            # The containerd image store drops the digest of a running image once its tag
            # moves on. Pull the pinned digest again when it is exactly that image.
            pinned=$(pin_get "$(var_name "$component" "$slot")")
            if [ -z "$digest" ] && [ "${pinned##*@}" = "$id" ]; then
                log "$component-$slot: restoring the digest of its running image"
                pull_image "$pinned" || log "$component-$slot: cannot pull its pinned image"
                digest=$(digest_ref "$id")
            fi
            case $digest in
                *@sha256:*) pin_set "$(var_name "$component" "$slot")" "$digest" ;;
                *) die "cannot pin $component-$slot; no repository digest for its running image" ;;
            esac
        done
    done
}

pin_missing_slots() {
    local component slot digest
    for component in gateway web; do
        digest=$(digest_ref "$(repo_image "$component")")
        for slot in blue green; do
            [ -n "$(container_image_id "$component-$slot")" ] && continue
            case $digest in
                *@sha256:*) pin_set "$(var_name "$component" "$slot")" "$digest" ;;
                *) die "cannot pin initial $component-$slot image" ;;
            esac
        done
    done
}

active_slot() { # active_slot gateway|web
    routing_run status --file "$ACTIVE_FILE" | sed -n "s/^$1=//p"
}

idle_slot() { if [ "$1" = blue ]; then echo green; else echo blue; fi; }

probe_url() { # probe_url gateway|web blue|green
    if [ "$1" = gateway ]; then printf 'http://gateway-%s:8080' "$2"; else printf 'http://web-%s:80' "$2"; fi
}

wait_healthy() { # wait_healthy SERVICE TIMEOUT_SECONDS
    local service=$1 deadline=$(( $(date +%s) + $2 )) cid state
    while :; do
        cid=$(compose ps -q "$service" 2>/dev/null | head -n 1)
        if [ -n "$cid" ]; then
            state=$(docker inspect --format '{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}' "$cid")
        else
            state=missing
        fi
        case $state in
            healthy|running) return 0 ;;   # running covers services without a healthcheck
        esac
        [ "$(date +%s)" -lt "$deadline" ] || return 1
        sleep 5
    done
}

switch_component() { # switch_component gateway|web
    local component=$1 active idle var target_image target_id current_id
    active=$(active_slot "$component")
    [ "$active" = blue ] || [ "$active" = green ] || die "cannot read active $component slot"
    idle=$(idle_slot "$active")
    target_image=$(repo_image "$component")

    pull_image "$target_image" \
        || { log "$component: cannot pull $target_image within ${PULL_TIMEOUT}s; keeping $active"; return 1; }
    target_id=$(image_id "$target_image")
    [ -n "$target_id" ] || { log "$component: cannot inspect target image; keeping current slot"; return 1; }
    current_id=$(container_image_id "$component-$active")
    if [ -z "$current_id" ]; then
        log "$component: active slot $active is not running; starting it unchanged"
        compose up -d --pull missing --no-deps "$component-$active"
        current_id=$(container_image_id "$component-$active")
    fi
    if [ "$target_id" = "$current_id" ]; then
        log "$component: active slot $active already runs the newest image; nothing to do"
        return 0
    fi

    local digest; digest=$(digest_ref "$target_image")
    case $digest in *@sha256:*) ;; *) log "$component: image digest unavailable; keeping $active"; return 1 ;; esac
    var=$(var_name "$component" "$idle")
    log "$component: updating idle slot $idle"
    pin_set "$var" "$digest" || { log "$component: cannot persist image pin; keeping $active"; return 1; }
    compose up -d --pull missing --no-deps "$component-$idle" \
        || { log "$component: idle slot failed to start; active slot untouched"; return 1; }
    wait_healthy "$component-$idle" 180 \
        || { log "$component: idle slot never became healthy; traffic stays on $active"; return 1; }

    log "$component: switching traffic $active -> $idle"
    routing_run set-active --component "$component" --file "$ACTIVE_FILE" --target "$idle" \
        --probe-url "$(probe_url "$component" "$idle")" --proxy-url http://traefik:8080 \
        --host "${BIZCONNECT_DOMAIN:?BIZCONNECT_DOMAIN must be set for the switch}" \
        || { log "$component: switch failed; routing.py restored the previous slot"; return 1; }

    # The previous slot was already pinned by freeze_slots before any pull.
    log "$component: now serving from $idle (previous slot $active kept running for rollback)"
}

initialize_stack() {
    local attempt
    for attempt in 1 2 3; do
        compose up -d --pull missing --remove-orphans --no-recreate && return 0
        # Retry only a transient readiness failure, never bad configuration.
        # Autoheal can restart the dependency between Compose failing and ps.
        if [ "$attempt" = 3 ] || ! compose ps -a --format '{{.Status}}' | grep -Ei 'unhealthy|health: starting|restarting' >/dev/null; then
            return 1
        fi
        log "unhealthy dependency during initialization, retrying in 20s (attempt $attempt/3)"
        sleep 20
    done
}

cmd_web() {
    cd "$REPO_DIR"
    freeze_slots web
    switch_component web
}

cmd_update() {
    cd "$REPO_DIR"
    log "git pull"
    git pull --ff-only -q || die "git pull failed"
    freeze_slots
    log "pulling images (limit ${PULL_TIMEOUT}s)"
    local pull_rc=0
    pull_images || pull_rc=$?
    case $pull_rc in
        0) ;;
        124|137) die "image pull exceeded ${PULL_TIMEOUT}s; leaving the current deployment running" ;;
        *) die "application image pull failed; leaving the current deployment running" ;;
    esac

    pin_missing_slots
    # Start missing services in dependency order, without replacing existing slots.
    # Changing a tag reference to a digest can itself trigger Compose recreation,
    # even when both references identify the same image.
    # --pull missing: images were just pulled (or the pull timed out); do not let
    # pull_policy: always trigger a second, unbounded download here.
    initialize_stack || die "initialization failed"
    # Recreate backend/edge services only. --no-deps prevents Traefik dependencies
    # from recreating either slot; slot updates belong exclusively to switch_component.
    local services=() service
    while IFS= read -r service; do
        case $service in gateway-blue|gateway-green|web-blue|web-green) ;; *) services+=("$service") ;; esac
    done < <(compose config --services)
    [ "${#services[@]}" -gt 0 ] || die "cannot resolve backend services"
    log "updating backend services"
    compose up -d --pull missing --no-deps "${services[@]}" || die "compose up failed"

    local rc=0
    switch_component gateway || rc=1
    switch_component web || rc=1

    log "pruning dangling images"
    docker image prune -f >/dev/null || true
    [ "$rc" -eq 0 ] || die "one or more slot switches failed; failed components keep their previous route"
    log "update complete"
}

cmd_rollback() {
    local component=${1:-}
    [ "$component" = gateway ] || [ "$component" = web ] || die "usage: deploy.sh rollback <gateway|web>"
    cd "$REPO_DIR"
    local active idle
    active=$(active_slot "$component"); idle=$(idle_slot "$active")
    log "$component: rolling traffic back $active -> $idle (slot $idle keeps its current image)"
    wait_healthy "$component-$idle" 30 || die "$component-$idle is not running/healthy; cannot roll back"
    routing_run set-active --component "$component" --file "$ACTIVE_FILE" --target "$idle" \
        --probe-url "$(probe_url "$component" "$idle")" --proxy-url http://traefik:8080 \
        --host "${BIZCONNECT_DOMAIN:?BIZCONNECT_DOMAIN must be set for the switch}" \
        || die "rollback switch failed; routing.py restored the previous slot"
    log "$component: rollback complete, serving from $idle"
}

cmd_status() {
    cd "$REPO_DIR"
    routing_run status --file "$ACTIVE_FILE"
    local component slot var
    for component in gateway web; do
        for slot in blue green; do
            var=$(var_name "$component" "$slot")
            printf '%s=%s\n' "$var" "$(pin_get "$var")"
        done
    done
}

main() {
    local command=${1:-update}
    shift || true
    # BIZCONNECT_DOMAIN for switches: environment first, then .env, then server.conf.
    if [ -z "${BIZCONNECT_DOMAIN:-}" ]; then
        BIZCONNECT_DOMAIN=$(conf_get BIZCONNECT_DOMAIN)
        export BIZCONNECT_DOMAIN
    fi
    case $command in
        update)   cmd_update ;;
        web)      cmd_web ;;
        rollback) cmd_rollback "$@" ;;
        status)   cmd_status ;;
        *) die "usage: deploy.sh [update|web|rollback <gateway|web>|status]" ;;
    esac
}

if [ "${BASH_SOURCE[0]}" = "$0" ]; then
    # Serialize whole runs; cron fires every 10 minutes and must never overlap.
    if [ "${BIZCONNECT_DEPLOY_NO_LOCK:-}" != 1 ]; then
        exec 9>"$LOCK_FILE"
        flock -n 9 || { echo "another deploy run holds $LOCK_FILE" >&2; exit 0; }
    fi
    main "$@"
fi
