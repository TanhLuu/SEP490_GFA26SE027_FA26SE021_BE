#!/bin/sh
set -eu

case "${TEST_NUMBER:-1}" in
    1) script=01-smoke-test.js ;;
    2) script=02-event-qr-spike.js ;;
    3) script=03-b2b-directory-load.js ;;
    4) script=04-community-feed-cache.js ;;
    8) script=07-extreme-stress-1000-vus.js ;;
    *) echo 'Choose TEST_NUMBER=1, 2, 3, 4 or 8; legacy AI/mixed tests remain blocked.' >&2; exit 2 ;;
esac
export TEST_PROFILE=${TEST_PROFILE:-verify}
case "$TEST_PROFILE" in verify|load) ;; *) echo 'TEST_PROFILE must be verify or load' >&2; exit 2 ;; esac
export TESTID=${TESTID:-test-${TEST_NUMBER:-1}-$(date -u +%Y%m%d-%H%M%S)-$(od -An -N4 -tx1 /dev/urandom | tr -d ' \n')}
case "$TESTID" in ''|*[!a-zA-Z0-9_.-]*) echo 'TESTID must contain only letters, digits, dot, underscore or hyphen' >&2; exit 2 ;; esac
[ "${#TESTID}" -le 101 ] || { echo 'TESTID is too long' >&2; exit 2; }
export LOADTEST_SCOPE=$script
results_dir=${K6_RESULTS_DIR:-/results}
export SUMMARY_PATH=$results_dir/$TESTID.summary.json
mkdir -p "$results_dir"
[ ! -e "$SUMMARY_PATH" ] || { echo 'TESTID already has a result; choose a new TESTID' >&2; exit 2; }
exec k6 run --tag "testid=$TESTID" -o experimental-prometheus-rw "/opt/loadtests/$script"
