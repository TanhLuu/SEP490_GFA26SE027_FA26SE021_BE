#!/bin/bash
# Run every verified k6 workload on the VPS (server mode) with one command.
#
#   bash tests/loadtests/run-all.sh <subdomain|tenant-guid> [verify|load]
#
#   verify (default): each test a few seconds with 1-2 virtual users; safe on a live system.
#   load:             real load. Test 1 uses 3 VUs, test 4 ramps to 100 VUs (fixed in its
#                     script), test 8 uses LOADTEST_VUS (default 20 here, never 1000).
#
# Tests 1, 4 and 8 always run. Test 3 (B2B directory) runs only when ACCESS_TOKEN or
# LOADTEST_EMAIL + LOADTEST_PASSWORD are exported. Test 2 writes real check-ins and needs a
# prepared fixture, so it is never run from here. Tests 5, 6, 7 are blocked in their scripts.
# The serving gateway slot is read from Traefik itself, so this never waits for deploy.sh.
set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.." || exit 1
TARGET=${1:-}
PROFILE=${2:-verify}
VUS=${LOADTEST_VUS:-20}
K6_IMAGE=${K6_IMAGE:-grafana/k6:1.0.0}

usage() { echo "Cách dùng: bash tests/loadtests/run-all.sh <tên-miền-con|tenant-guid> [verify|load]" >&2; exit 2; }
[ -n "$TARGET" ] || usage
case $PROFILE in verify|load) ;; *) usage ;; esac
case $VUS in ''|*[!0-9]*) echo "LOADTEST_VUS phải là số nguyên" >&2; exit 2 ;; esac
[ "$VUS" -ge 1 ] && [ "$VUS" -le 1000 ] || { echo "LOADTEST_VUS phải từ 1 đến 1000" >&2; exit 2; }

DOMAIN=$(grep -h '^BIZCONNECT_DOMAIN=' .env deploy/server.conf 2>/dev/null | head -1 | cut -d= -f2)
[ -n "$DOMAIN" ] || { echo "Không đọc được BIZCONNECT_DOMAIN trong .env hoặc deploy/server.conf" >&2; exit 1; }

# Active gateway slot, as Traefik routes it right now.
SLOT=$(curl -s -m 10 -o /dev/null -D - -H "Host: $DOMAIN" http://127.0.0.1/health/ready \
    | tr -d '\r' | sed -n 's/^[Xx]-[Bb]iz[Cc]onnect-[Gg]ateway-[Ss]lot: *//p' | head -1)
case $SLOT in blue|green) ;; *) echo "Không xác định được slot gateway đang phục vụ (web có đang chạy không?)" >&2; exit 1 ;; esac

# Tenant: accept a GUID, a subdomain, or a full URL such as https://tanbinh.example.com.
if [[ $TARGET =~ ^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$ ]]; then
    TENANT_ID=$TARGET; SUB=$TARGET
else
    SUB=${TARGET#*://}; SUB=${SUB%%/*}; SUB=${SUB%%.*}
    TENANT_ID=$(curl -s -m 10 -H "Host: $DOMAIN" "http://127.0.0.1/platform-tenant/api/public/tenant-sites/$SUB" \
        | grep -o '"tenantId":"[^"]*"' | head -1 | cut -d'"' -f4)
    [ -n "$TENANT_ID" ] || { echo "Không tìm thấy hiệp hội có tên miền con '$SUB'" >&2; exit 1; }
fi

# Pull the k6 image once, bounded, before any test (a stalled registry must not hang the run).
if ! docker image inspect "$K6_IMAGE" >/dev/null 2>&1; then
    echo "Đang tải $K6_IMAGE (tối đa 10 phút)..."
    timeout --kill-after=30 600 docker pull -q "$K6_IMAGE" >/dev/null \
        || { echo "Không tải được $K6_IMAGE; thử lại sau ít phút" >&2; exit 1; }
fi

tests=(1 4 8)
if [ -n "${ACCESS_TOKEN:-}" ] || { [ -n "${LOADTEST_EMAIL:-}" ] && [ -n "${LOADTEST_PASSWORD:-}" ]; }; then
    tests=(1 3 4 8)
fi

echo "Hiệp hội: $SUB ($TENANT_ID) | Gateway: $SLOT | Chế độ: $PROFILE$([ "$PROFILE" = load ] && echo " | Bài 8: $VUS VUs")"
[ "$PROFILE" = load ] && echo "Lưu ý: bài 4 chế độ load tự tăng tới 100 VUs trong khoảng 1 phút 45 giây."
[ "${#tests[@]}" -eq 3 ] && echo "Bỏ qua bài 3 (B2B): chưa có ACCESS_TOKEN hoặc LOADTEST_EMAIL + LOADTEST_PASSWORD."

declare -A label=([1]="Gateway /health" [3]="Danh bạ B2B" [4]="Bài viết công khai" [8]="Trang chủ + bài viết")
declare -A status
failed=0
for t in "${tests[@]}"; do
    testid="test-$t-$(date -u +%Y%m%d-%H%M%S)-$RANDOM"
    echo; echo "================ BÀI $t: ${label[$t]} ($testid) ================"
    docker compose run --rm --no-deps \
        -e BASE_URL="http://gateway-$SLOT:8080" -e TENANT_ID="$TENANT_ID" \
        -e TEST_NUMBER="$t" -e TEST_PROFILE="$PROFILE" -e LOADTEST_VUS="$VUS" -e TESTID="$testid" \
        -e ACCESS_TOKEN -e LOADTEST_EMAIL -e LOADTEST_PASSWORD \
        k6 2>&1 | grep -E 'Result:|http_req_duration|http_req_failed|checks|iterations\.|Preflight|Error|error' | grep -v '^\s*$'
    summary="tests/loadtests/results/$testid.summary.json"
    s=$(grep -o '"status": "[A-Z_]*"' "$summary" 2>/dev/null | head -1 | cut -d'"' -f4)
    status[$t]=${s:-NO_SUMMARY}
    [ "${status[$t]}" = PASSED_CONFIGURED_CHECKS ] || failed=1
done

echo; echo "================ TỔNG KẾT ($PROFILE) ================"
for t in "${tests[@]}"; do
    if [ "${status[$t]}" = PASSED_CONFIGURED_CHECKS ]; then mark="[ĐẠT]"; else mark="[LỖI]"; fi
    printf '%s Bài %s - %s: %s\n' "$mark" "$t" "${label[$t]}" "${status[$t]}"
done
echo "File kết quả: tests/loadtests/results/  |  Grafana: dashboard 'Verified Load Tests', chọn Test ID ở trên"
exit "$failed"
