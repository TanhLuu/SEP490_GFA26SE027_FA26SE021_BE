#!/bin/bash
# Run every verified k6 workload on the VPS (server mode) with one command.
#
#   bash tests/loadtests/run-all.sh <subdomain|tenant-guid> [verify|load]
#   LOADTEST_TESTS="3" LOADTEST_VUS=1000 bash tests/loadtests/run-all.sh <subdomain> load
#                     run only the listed tests (1, 2, 3), e.g. to ramp test 3 alone.
#
#   verify (default): each test a few seconds with 1-2 virtual users; safe on a live system.
#   load:             real load. Test 1 uses 3 VUs, test 2 ramps to 100 VUs (fixed in its
#                     script), test 3 uses LOADTEST_VUS (default 20 here, at most 1000).
#
# Tests: 1 Gateway /health, 2 public articles, 3 landing + articles read load. Test 3 also
# reads the B2B directory when INCLUDE_B2B=1 with ACCESS_TOKEN or LOADTEST_EMAIL +
# LOADTEST_PASSWORD of a member business exported.
# The serving gateway slot is read from Traefik itself, so this never waits for deploy.sh.
set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.." || exit 1
TARGET=${1:-}
PROFILE=${2:-verify}
VUS=${LOADTEST_VUS:-20}
K6_IMAGE=${K6_IMAGE:-grafana/k6:1.0.0}
ONLY=${LOADTEST_TESTS:-}

usage() { echo "Cách dùng: bash tests/loadtests/run-all.sh <tên-miền-con|tenant-guid> [verify|load]" >&2; exit 2; }
[ -n "$TARGET" ] || usage
case $PROFILE in verify|load) ;; *) usage ;; esac
case $VUS in ''|*[!0-9]*) echo "LOADTEST_VUS phải là số nguyên" >&2; exit 2 ;; esac
[ "$VUS" -ge 1 ] && [ "$VUS" -le 1000 ] || { echo "LOADTEST_VUS phải từ 1 đến 1000" >&2; exit 2; }

# Same precedence as Compose: the root .env overrides deploy/server.conf. Quotes and CR are stripped.
setting() { grep -h "^$1=" .env deploy/server.conf 2>/dev/null | head -1 | cut -d= -f2- | tr -d '\r"'"'"; }
DOMAIN=$(setting BIZCONNECT_DOMAIN)
PORT=$(setting BIZCONNECT_HTTP_PORT); PORT=${PORT:-80}
[ -n "$DOMAIN" ] || { echo "Không đọc được BIZCONNECT_DOMAIN trong .env hoặc deploy/server.conf" >&2; exit 1; }
EDGE="http://127.0.0.1:$PORT"

# Active gateway slot, as Traefik routes it right now.
SLOT=$(curl -s -m 10 -o /dev/null -D - -H "Host: $DOMAIN" "$EDGE/health/ready" \
    | tr -d '\r' | sed -n 's/^[Xx]-[Bb]iz[Cc]onnect-[Gg]ateway-[Ss]lot: *//p' | head -1)
case $SLOT in blue|green) ;; *) echo "Không xác định được slot gateway đang phục vụ (web có đang chạy không?)" >&2; exit 1 ;; esac

# Tenant: accept a GUID, a subdomain, or a full URL such as https://tanbinh.example.com.
if [[ $TARGET =~ ^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$ ]]; then
    TENANT_ID=$TARGET; SUB=$TARGET
else
    SUB=${TARGET#*://}; SUB=${SUB%%/*}; SUB=${SUB%%.*}
    TENANT_ID=$(curl -s -m 10 -H "Host: $DOMAIN" "$EDGE/platform-tenant/api/public/tenant-sites/$SUB" \
        | grep -o '"tenantId":"[^"]*"' | head -1 | cut -d'"' -f4)
    [ -n "$TENANT_ID" ] || { echo "Không tìm thấy hiệp hội có tên miền con '$SUB'" >&2; exit 1; }
fi

# Pull the k6 image once, bounded, before any test (a stalled registry must not hang the run).
if ! docker image inspect "$K6_IMAGE" >/dev/null 2>&1; then
    echo "Đang tải $K6_IMAGE (tối đa 10 phút)..."
    timeout --kill-after=30 600 docker pull -q "$K6_IMAGE" >/dev/null \
        || { echo "Không tải được $K6_IMAGE; thử lại sau ít phút" >&2; exit 1; }
fi

tests=(1 2 3)
if [ -n "$ONLY" ]; then
    read -r -a tests <<< "${ONLY//,/ }"
    for t in "${tests[@]}"; do
        case $t in 1|2|3) ;; *) echo "LOADTEST_TESTS chỉ nhận 1, 2, 3" >&2; exit 2 ;; esac
    done
fi
if [ "${INCLUDE_B2B:-}" = 1 ] && [ -z "${ACCESS_TOKEN:-}" ] && { [ -z "${LOADTEST_EMAIL:-}" ] || [ -z "${LOADTEST_PASSWORD:-}" ]; }; then
    echo "INCLUDE_B2B=1 cần ACCESS_TOKEN hoặc LOADTEST_EMAIL + LOADTEST_PASSWORD của doanh nghiệp hội viên" >&2; exit 2
fi

echo "Hiệp hội: $SUB ($TENANT_ID) | Gateway: $SLOT | Chế độ: $PROFILE$([ "$PROFILE" = load ] && echo " | Bài 3: $VUS VUs")"
[[ $PROFILE = load && " ${tests[*]} " = *" 2 "* ]] && echo "Lưu ý: bài 2 chế độ load tự tăng tới 100 VUs trong khoảng 1 phút 45 giây."
[[ $PROFILE = load && " ${tests[*]} " = *" 3 "* && $VUS -gt 300 ]] && echo "Cảnh báo: bài 3 với $VUS VUs chạy cùng máy với hệ thống; mở cửa sổ khác theo dõi 'docker stats' và 'free -h', Ctrl+C để dừng."

declare -A label=([1]="Gateway /health" [2]="Bài viết công khai" [3]="Trang chủ + bài viết$([ "${INCLUDE_B2B:-}" = 1 ] && echo " + danh bạ B2B")")
declare -A status
failed=0
for t in "${tests[@]}"; do
    testid="test-$t-$(date -u +%Y%m%d-%H%M%S)-$RANDOM"
    echo; echo "================ BÀI $t: ${label[$t]} ($testid) ================"
    docker compose run --rm --no-deps \
        -e BASE_URL="http://gateway-$SLOT:8080" -e TENANT_ID="$TENANT_ID" \
        -e TEST_NUMBER="$t" -e TEST_PROFILE="$PROFILE" -e LOADTEST_VUS="$VUS" -e TESTID="$testid" \
        -e INCLUDE_B2B -e ACCESS_TOKEN -e LOADTEST_EMAIL -e LOADTEST_PASSWORD \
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
