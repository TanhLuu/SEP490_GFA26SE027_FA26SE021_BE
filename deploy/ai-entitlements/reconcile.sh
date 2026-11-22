#!/bin/sh
# One serial scheduler around the existing operator. No tokens or payload logs.
set -eu
state=${RECONCILE_STATE_DIR:-/run/entitlement-state}
lease=${AiEntitlement__ValiditySeconds:-120}
interval=${RECONCILE_INTERVAL_SECONDS:-30}
page_size=${RECONCILE_PAGE_SIZE:-50}
max_pages=${RECONCILE_MAX_PAGES:-10}
timeout_seconds=${RECONCILE_INVOCATION_TIMEOUT_SECONDS:-60}
integer() { case "$1" in ''|*[!0-9]*) exit 2;; esac; [ "$1" -ge "$2" ] && [ "$1" -le "$3" ] || exit 2; }
integer "$lease" 10 3600
integer "$interval" 1 60
integer "$page_size" 1 200
integer "$max_pages" 1 100
integer "$timeout_seconds" 1 3600
[ "$interval" -lt "$lease" ] || exit 2

if [ "${1:-}" = --health ]; then
    [ -f "$state/completed-start" ] && [ -f "$state/last-exit" ] || exit 1
    [ "$(cat "$state/last-exit")" = 0 ] || exit 1
    oldest=$(cat "$state/completed-start")
    integer "$oldest" 1 9999999999
    [ "$(($(date +%s) - oldest))" -lt "$lease" ]
    exit $?
fi

mkdir -p "$state"
# A process-held file lock protects schedulers using the same state directory.
# Deployment must run exactly one replica per Platform database.
exec 9> "$state/lock"
flock -n 9 || { echo '{"event":"scheduler_already_running"}'; exit 2; }
output=$(mktemp)
child=
cleanup() { if [ -n "$child" ]; then kill "$child" 2>/dev/null || :; wait "$child" 2>/dev/null || :; fi; rm -f "$output"; }
trap cleanup EXIT
trap 'exit 0' TERM INT
write_state() { printf '%s\n' "$2" > "$state/$1.tmp"; mv "$state/$1.tmp" "$state/$1"; }
successes=0
failures=0
previous_start=0
while :; do
    started=$(date +%s)
    write_state last-start "$started"
    printf '{"event":"reconciliation_started","at":%s}\n' "$started"
    cursor=
    tenants=0
    batches=0
    code=0
    while :; do
        set -- dotnet /app/BizConnect.PlatformTenant.API.dll --sync-ai-entitlements "--page-size=$page_size" "--max-pages=$max_pages"
        [ -z "$cursor" ] || set -- "$@" "--after-tenant=$cursor"
        timeout --kill-after=5 "$timeout_seconds" "$@" > "$output" 2>&1 &
        child=$!
        code=0
        wait "$child" || code=$?
        child=
        [ "$code" -eq 0 ] || break
        result=$(sed -n 's/^AI_ENTITLEMENT_SYNC_OK Sent=\([0-9][0-9]*\) NextTenant=\([A-Za-z0-9-]*\)$/\1 \2/p' "$output")
        set -- $result
        if [ "$#" -ne 2 ]; then code=65; break; fi
        integer "$1" 0 20000
        tenants=$((tenants + $1))
        batches=$((batches + 1))
        next=$2
        [ "$next" != DONE ] || break
        case "$next" in ????????-????-????-????-????????????) ;; *) code=65; break;; esac
        case "$next" in *[!0-9a-fA-F-]*) code=65; break;; esac
        if [ "$next" = "$cursor" ]; then code=65; break; fi
        cursor=$next
    done
    finished=$(date +%s)
    duration=$((finished - started))
    write_state last-exit "$code"
    if [ "$code" -eq 0 ]; then
        successes=$((successes + 1))
        write_state completed-start "$started"
        write_state last-completed "$finished"
        gap=$duration
        [ "$previous_start" -eq 0 ] || gap=$((finished - previous_start))
        previous_start=$started
        printf '{"event":"reconciliation_completed","started":%s,"at":%s,"duration_seconds":%s,"tenants":%s,"batches":%s,"successes":%s,"failures":%s,"coverage_age_seconds":%s}\n' "$started" "$finished" "$duration" "$tenants" "$batches" "$successes" "$failures" "$gap"
        if [ "$gap" -gt 60 ] || [ "$gap" -ge "$lease" ]; then
            printf '{"event":"coverage_lag","age_seconds":%s,"lease_seconds":%s}\n' "$gap" "$lease"
        fi
    else
        failures=$((failures + 1))
        write_state last-failure "$finished"
        printf '{"event":"reconciliation_failed","at":%s,"duration_seconds":%s,"exit_code":%s,"completed_tenants":%s,"completed_batches":%s,"successes":%s,"failures":%s}\n' "$finished" "$duration" "$code" "$tenants" "$batches" "$successes" "$failures"
        # Restart the complete keyset scan. Partial sends remain safely ordered.
    fi
    : > "$output"
    delay=$((interval - duration))
    [ "$delay" -gt 0 ] || delay=1
    sleep "$delay" &
    child=$!
    wait "$child" || :
    child=
done
