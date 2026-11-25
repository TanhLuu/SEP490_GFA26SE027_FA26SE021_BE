#!/bin/bash
# Run every verified k6 workload on the VPS (server mode) with one command.
#
#   bash tests/loadtests/run-all.sh [subdomain|tenant-guid] [verify|load|full]
#
#   The association defaults to LOADTEST_TENANT, else hoabinh, so `run-all.sh full` is enough.
#
#   verify (default): each test a few seconds with 1-2 virtual users; safe on a live system.
#   load:             real load. Test 1 uses 3 VUs, test 2 ramps to 100 VUs (fixed in its
#                     script), test 3 uses LOADTEST_VUS (default 20 here, at most 1000).
#   full:             the whole capacity run in one go: tests 1 and 2 under load, then test 3 in
#                     two series: stress (pauses 0.1-0.35 s) through LOADTEST_STEPS (default
#                     "100 300 500 1000") and real users (pauses LOADTEST_USER_THINK, default 1-3 s)
#                     through LOADTEST_USER_STEPS (default "250 500 1000"). A failing step ends its
#                     series; free RAM below LOADTEST_MIN_FREE_MB (default 700) ends the run. CPU per
#                     container is sampled while each step holds its peak; one table at the end.
#
#   LOADTEST_TESTS="3" LOADTEST_VUS=1000 bash tests/loadtests/run-all.sh <subdomain> load
#                     run only the listed tests (1, 2, 3) in verify/load mode.
#
# Tests: 1 Gateway /health, 2 public articles, 3 landing + articles read load. Test 3 also
# reads the B2B directory when INCLUDE_B2B=1 with ACCESS_TOKEN or LOADTEST_EMAIL +
# LOADTEST_PASSWORD of a member business exported.
# The serving gateway slot is read from Traefik itself, so this never waits for deploy.sh.
set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.." || exit 1
# The first argument may be the profile alone: the association then defaults to hoabinh.
case ${1:-} in
    ''|verify|load|full) TARGET=${LOADTEST_TENANT:-hoabinh}; PROFILE=${1:-verify} ;;
    *) TARGET=$1; PROFILE=${2:-verify} ;;
esac
VUS=${LOADTEST_VUS:-20}
K6_IMAGE=${K6_IMAGE:-grafana/k6:1.0.0}
ONLY=${LOADTEST_TESTS:-}
STEPS=${LOADTEST_STEPS:-100 300 500 1000}
MIN_FREE_MB=${LOADTEST_MIN_FREE_MB:-700}
USER_STEPS=${LOADTEST_USER_STEPS:-250 500 1000}
STRESS_THINK=0.1-0.35
USER_THINK=${LOADTEST_USER_THINK:-1-3}

usage() { echo "Cách dùng: bash tests/loadtests/run-all.sh [tên-miền-con|tenant-guid] [verify|load|full] (mặc định hoabinh)" >&2; exit 2; }
is_vus() { case $1 in ''|*[!0-9]*) return 1 ;; esac; [ "$1" -ge 1 ] && [ "$1" -le 1000 ]; }
case $PROFILE in verify|load|full) ;; *) usage ;; esac
is_vus "$VUS" || { echo "LOADTEST_VUS phải là số nguyên từ 1 đến 1000" >&2; exit 2; }
for v in $STEPS $USER_STEPS; do is_vus "$v" || { echo "LOADTEST_STEPS/LOADTEST_USER_STEPS chỉ gồm số nguyên từ 1 đến 1000" >&2; exit 2; }; done
for th in "$USER_THINK" "${LOADTEST_THINK:-$STRESS_THINK}"; do
    [[ $th =~ ^[0-9]+(\.[0-9]+)?-[0-9]+(\.[0-9]+)?$ ]] || { echo "Thời gian nghỉ phải dạng min-max giây, ví dụ 1-3" >&2; exit 2; }
done
case $MIN_FREE_MB in ''|*[!0-9]*) echo "LOADTEST_MIN_FREE_MB phải là số nguyên" >&2; exit 2 ;; esac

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

# Tenant: accept a GUID, a subdomain, or a full URL such as https://hoabinh.example.com.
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

if [ "${INCLUDE_B2B:-}" = 1 ] && [ -z "${ACCESS_TOKEN:-}" ] && { [ -z "${LOADTEST_EMAIL:-}" ] || [ -z "${LOADTEST_PASSWORD:-}" ]; }; then
    echo "INCLUDE_B2B=1 cần ACCESS_TOKEN hoặc LOADTEST_EMAIL + LOADTEST_PASSWORD của doanh nghiệp hội viên" >&2; exit 2
fi

# Plan: each step is "<test> <profile> <vus> <think> <series>". Series: base (tests 1-2),
# stress (test 3 without pauses) and users (test 3 with real-user pauses). A failing step
# ends its own series only; the RAM guard ends the whole run.
plan=()
if [ "$PROFILE" = full ]; then
    plan=("1 load $VUS - base" "2 load $VUS - base")
    for v in $STEPS; do plan+=("3 load $v $STRESS_THINK stress"); done
    for v in $USER_STEPS; do plan+=("3 load $v $USER_THINK users"); done
else
    tests=(1 2 3)
    if [ -n "$ONLY" ]; then
        read -r -a tests <<< "${ONLY//,/ }"
        for t in "${tests[@]}"; do
            case $t in 1|2|3) ;; *) echo "LOADTEST_TESTS chỉ nhận 1, 2, 3" >&2; exit 2 ;; esac
        done
    fi
    for t in "${tests[@]}"; do plan+=("$t $PROFILE $VUS ${LOADTEST_THINK:-$STRESS_THINK} base"); done
fi

declare -A label=([1]="Gateway /health" [2]="Bài viết công khai" [3]="Trang chủ + bài viết$([ "${INCLUDE_B2B:-}" = 1 ] && echo " + B2B")")
declare -A short=([1]="health" [2]="articles" [3]="landing+articles")
free_mb() { awk '/^MemAvailable:/ {print int($2/1024)}' /proc/meminfo 2>/dev/null; }
top_containers() { docker stats --no-stream --format '{{.CPUPerc}}\t{{.MemUsage}}\t{{.Name}}' 2>/dev/null | sort -rn | head -6 | sed 's/^/    /'; }

echo "Hiệp hội: $SUB ($TENANT_ID) | Gateway: $SLOT | Chế độ: $PROFILE | RAM trống: $(free_mb) MB | $(nproc 2>/dev/null) vCPU"
case $PROFILE in
    full) echo "Chạy: bài 1, bài 2 (tải thật); bài 3 stress (nghỉ $STRESS_THINK s) với $STEPS VUs; bài 3 người dùng thật (nghỉ $USER_THINK s) với $USER_STEPS VUs."
          echo "Mỗi chuỗi dừng ở mức lỗi đầu tiên; cả lần chạy dừng khi RAM trống < $MIN_FREE_MB MB. Khoảng 3 phút + 1 phút mỗi mức." ;;
    load) [ "$VUS" -gt 300 ] && echo "Cảnh báo: bài 3 với $VUS VUs chạy cùng máy với hệ thống; Ctrl+C để dừng." ;;
esac

rows=()
failed=0
stopped=""
skip_series=""
sample=$(mktemp)
trap 'rm -f "$sample"' EXIT
for step in "${plan[@]}"; do
    read -r t profile vus think series <<< "$step"
    [ "$series" = "$skip_series" ] && continue
    if [ "$PROFILE" = full ]; then
        free=$(free_mb)
        if [ -n "$free" ] && [ "$free" -lt "$MIN_FREE_MB" ]; then
            stopped="RAM trống còn $free MB (< $MIN_FREE_MB MB) trước bài $t ($vus VUs)"; break
        fi
    fi
    testid="test-$t-$(date -u +%Y%m%d-%H%M%S)-$RANDOM"
    title="BÀI $t: ${label[$t]}"
    [ "$t" = 3 ] && [ "$profile" = load ] && title="$title - $vus VUs, nghỉ $think s"
    echo; echo "================ $title ($testid) ================"
    echo "Đang chạy..."
    # Under-load sample: which containers use the CPU while the step holds its peak.
    : > "$sample"
    if [ "$PROFILE" = full ] && [ "$t" != 1 ]; then
        ( sleep 32; { echo "--- Đang chịu tải: tải CPU (1 phút) $(cut -d' ' -f1 /proc/loadavg)"; top_containers; } > "$sample" ) &
        sampler=$!
    fi
    output=$(docker compose run --rm --no-deps \
        -e BASE_URL="http://gateway-$SLOT:8080" -e TENANT_ID="$TENANT_ID" \
        -e TEST_NUMBER="$t" -e TEST_PROFILE="$profile" -e LOADTEST_VUS="$vus" -e TESTID="$testid" \
        -e LOADTEST_THINK="${think/#-/$STRESS_THINK}" \
        -e INCLUDE_B2B -e ACCESS_TOKEN -e LOADTEST_EMAIL -e LOADTEST_PASSWORD \
        k6 2>&1)
    [ -n "${sampler:-}" ] && { wait "$sampler" 2>/dev/null; sampler=""; }
    echo "$output" | grep -E 'Result:|Metrics:|Preflight|Error|error' | grep -v '^\s*$'
    summary="tests/loadtests/results/$testid.summary.json"
    status=$(grep -o '"status": "[A-Z_]*"' "$summary" 2>/dev/null | head -1 | cut -d'"' -f4)
    status=${status:-NO_SUMMARY}
    metrics=$(echo "$output" | sed -n 's/^Metrics: //p' | tail -1)
    m() { echo "$metrics" | tr ' ' '\n' | sed -n "s/^$1=//p"; }
    [ -s "$sample" ] && cat "$sample"
    [ "$PROFILE" = full ] && echo "--- Sau bước này: RAM trống $(free_mb) MB"
    if [ "$status" = PASSED_CONFIGURED_CHECKS ]; then mark="ĐẠT"; else mark="LỖI"; failed=1; fi
    rows+=("$(printf '%-5s %-24s %-8s %6s %9s %8s %8s %8s %7s %8s' "$mark" "Bài $t ${short[$t]}" "$think" "$(m vus_max)" "$(m requests)" "$(m rps)" "$(m p95_ms)" "$(m p99_ms)" "$(m error_pct)" "$(free_mb)")")
    if [ "$PROFILE" = full ] && [ "$mark" = LỖI ] && [ "$series" != base ]; then
        echo "--- Chuỗi '$series' dừng: không đạt ở $vus VUs."
        skip_series=$series
    fi
done

echo; echo "================ TỔNG KẾT ($PROFILE) ================"
printf '%-5s %-24s %-8s %6s %9s %8s %8s %8s %7s %8s\n' "KQ" "Bài" "Nghỉ s" "VUs" "Request" "Req/s" "p95 ms" "p99 ms" "Lỗi %" "RAM MB"
printf '%s\n' "${rows[@]}"
[ -n "$stopped" ] && echo "Đã dừng: $stopped."
if [ "$PROFILE" = full ]; then
    best() { printf '%s\n' "${rows[@]}" | awk -v th="$1" '$1=="ĐẠT" && $3=="3" && $(NF-7)==th {v=$(NF-6)} END {print v}'; }
    b=$(best "$STRESS_THINK"); [ -n "$b" ] && echo "Stress (nghỉ $STRESS_THINK s): mức cao nhất đạt $b VUs."
    b=$(best "$USER_THINK"); [ -n "$b" ] && echo "Người dùng thật (nghỉ $USER_THINK s): mức cao nhất đạt $b VUs."
    echo "Ngưỡng đạt: p95 < 1000 ms, p99 < 2500 ms, lỗi < 1%, 100% phản hồi hợp lệ."
fi
echo "File kết quả: tests/loadtests/results/  |  Grafana: dashboard 'Verified Load Tests', chọn Test ID ở trên"
exit "$failed"
