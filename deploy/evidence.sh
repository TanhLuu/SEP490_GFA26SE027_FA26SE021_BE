#!/bin/bash
# Collect operational evidence on the VPS in one run (read-only by default).
#
#   bash deploy/evidence.sh            # read-only checks, about 1 minute
#   bash deploy/evidence.sh --live     # also: autoheal restart drill, backup + scratch
#                                      # restore drill, small k6 run (about 3 more minutes)
#
# Prints every section to the screen (for screenshots) and saves the same text to
# evidence/evidence-<time>.txt (gitignored). Never prints passwords, tokens or keys:
# image digests are shortened and only the slot/COMPOSE_FILE lines of .env are shown.
set -uo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.." || exit 1
LIVE=0; [ "${1:-}" = --live ] && LIVE=1
mkdir -p evidence
OUT=evidence/evidence-$(date +%Y%m%d-%H%M%S).txt
exec > >(tee "$OUT") 2>&1

DOMAIN=$(grep -h '^BIZCONNECT_DOMAIN=' .env deploy/server.conf 2>/dev/null | head -1 | cut -d= -f2)
UPDATE_LOG=$HOME/bizconnect-update.log
P="docker compose --project-directory $PWD"
declare -a RESULT=()
pass() { RESULT+=("[ĐẠT] $1"); echo "  => ĐẠT: $1"; }
fail() { RESULT+=("[LỖI] $1"); echo "  => LỖI: $1"; }
section() { echo; echo "=================================================================="; echo " $1"; echo "=================================================================="; }
short() { sed -E 's/@sha256:([0-9a-f]{12})[0-9a-f]*/@sha256:\1.../g'; }

section "0. THÔNG TIN MÁY CHỦ"
echo "Thời điểm (giờ VN): $(TZ=Asia/Ho_Chi_Minh date '+%Y-%m-%d %H:%M:%S')"
echo "Máy chủ: $(hostname) | $(. /etc/os-release; echo "$PRETTY_NAME") | Docker $(docker version --format '{{.Server.Version}}' 2>/dev/null)"
echo "Tên miền: $DOMAIN"
echo "Commit đang chạy: $(git log -1 --format='%h %s')"
echo "CPU: $(nproc) nhân | RAM: $(free -h | awk '/^Mem:/{print $2" tổng, "$7" còn trống"}') | Ổ đĩa /: $(df -h / | awk 'NR==2{print $3" / "$2" ("$5")"}')"

section "1. CONTAINER VÀ RESTART POLICY (Docker tự bật lại container chết)"
$P ps --format 'table {{.Service}}\t{{.Status}}'
running=$($P ps --status running -q | wc -l)
echo "Đang chạy: $running container"
echo "Restart policy của các container đang chạy:"
docker inspect --format '{{.HostConfig.RestartPolicy.Name}}' $($P ps -q) 2>/dev/null | sort | uniq -c | sed 's/^/  /'
no_policy=$(docker inspect --format '{{.HostConfig.RestartPolicy.Name}}' $($P ps -q) 2>/dev/null | grep -cvx 'unless-stopped')
bad=$($P ps -a | grep -Eic 'unhealthy|restarting|exited \([1-9]')
[ "$running" -ge 25 ] && [ "$bad" -eq 0 ] && pass "$running container chạy, không container lỗi" || fail "$running container chạy, $bad container lỗi"
[ "$no_policy" -eq 0 ] && pass "mọi container chạy lâu dài có restart: unless-stopped" || fail "$no_policy container không có unless-stopped"

section "2. WEB VÀ API QUA TRAEFIK"
code_api=$(curl -s -o /dev/null -w '%{http_code}' -H "Host: $DOMAIN" http://127.0.0.1/health/ready)
code_web=$(curl -s -o /dev/null -w '%{http_code}' -H "Host: $DOMAIN" http://127.0.0.1/)
echo "GET /health/ready -> $code_api   |   GET / -> $code_web"
[ "$code_api" = 200 ] && [ "$code_web" = 200 ] && pass "web và API trả 200" || fail "web $code_web, API $code_api"

section "3. AUTOHEAL (tự khởi động lại container bị treo)"
$P ps autoheal --format '{{.Service}}: {{.Status}}'
docker inspect --format '{{range .Config.Env}}{{println .}}{{end}}' "$($P ps -q autoheal)" 2>/dev/null | grep -E 'AUTOHEAL_(CONTAINER_LABEL|INTERVAL)' | sed 's/^/  /'
watched=$(docker ps --filter label=bizconnect.autoheal=true --format '{{.Names}}' | wc -l)
echo "Số container được theo dõi: $watched"
echo "Lịch sử khởi động lại do autoheal (5 lần gần nhất):"
$P logs autoheal 2>/dev/null | grep -i restarting | tail -5 || true
[ "$watched" -gt 0 ] && $P ps autoheal | grep -q healthy && pass "autoheal chạy, theo dõi $watched container" || fail "autoheal không chạy hoặc không theo dõi container nào"

section "4. BLUE-GREEN (cập nhật gateway và web không gián đoạn)"
echo "Slot đang phục vụ (header Traefik trả về):"
curl -sI -H "Host: $DOMAIN" http://127.0.0.1/health/ready | grep -i x-bizconnect
curl -sI -H "Host: $DOMAIN" http://127.0.0.1/ | grep -i x-bizconnect
echo "Phiên bản ghim của từng slot (.env):"
grep -E '^(GATEWAY|WEB)_(BLUE|GREEN)_IMAGE=' .env | short
$P ps gateway-blue gateway-green web-blue web-green --format '{{.Service}}: {{.Status}}'
pins=$(grep -cE '^(GATEWAY|WEB)_(BLUE|GREEN)_IMAGE=.*@sha256:' .env)
echo "Lịch sử chuyển slot:"
grep -E 'switching|now serving|rollback' "$UPDATE_LOG" 2>/dev/null | tail -5 || echo "  (chưa có lần chuyển slot: chưa có phiên bản gateway/web mới kể từ khi cài)"
[ "$pins" -eq 4 ] && pass "4 slot đã ghim phiên bản, slot đang phục vụ trả lời qua Traefik" || fail "chỉ $pins/4 slot được ghim"

section "5. TỰ CẬP NHẬT (cron 10 phút)"
crontab -l 2>/dev/null | grep 'deploy.sh update' || echo "(chưa bật)"
echo "Lần chạy gần nhất:"; grep -E 'update complete|ERROR' "$UPDATE_LOG" 2>/dev/null | tail -3
ok_runs=$(grep -c 'update complete' "$UPDATE_LOG" 2>/dev/null); ok_runs=${ok_runs:-0}
echo "Số lần cập nhật thành công: $ok_runs"
crontab -l 2>/dev/null | grep -q 'deploy.sh update' && [ "$ok_runs" -gt 0 ] && pass "cron bật, $ok_runs lần cập nhật thành công" || fail "cron chưa bật hoặc chưa cập nhật thành công lần nào"

section "6. SAO LƯU DATABASE TỰ ĐỘNG (02:00 giờ VN)"
echo "Lịch trong container: $($P exec -T database-backup tail -1 /etc/cron.d/bizconnect-backup | cut -d' ' -f1-5)   (UTC; '0 19' = 02:00 giờ VN)"
echo "Các lần sao lưu do cron ghi log:"
$P logs --timestamps database-backup 2>/dev/null | grep -E 'Đã backup|Không hoàn tất' | tail -5
echo "Bản mới nhất của từng database:"
$P exec -T database-backup sh -c 'for d in /backups/*/; do f=$(ls -t $d*.dump 2>/dev/null | head -1); printf "  %-24s %s  %s\n" "$(basename $d)" "$(basename "$f")" "$(du -h "$f" | cut -f1)"; done'
# Only the databases' own folders; /backups/manual holds archives made by hand.
ndb=$($P exec -T database-backup sh -c 'ls -d /backups/*_db/ 2>/dev/null | wc -l')
echo "Tổng dung lượng sao lưu: $($P exec -T database-backup du -sh /backups | cut -f1)"
$P logs database-backup 2>/dev/null | grep -q 'Đã backup' && [ "$ndb" -eq 9 ] && pass "cron tự sao lưu đủ 9 database" || fail "chưa thấy lần sao lưu tự động hoặc thiếu database ($ndb/9)"

section "7. FCM (push thông báo)"
fcm=$(bash deploy/fcm/remote.sh status); echo "$fcm"
grep -qx 'fcm=enabled' <<<"$fcm" && pass "notification-service chạy với FCM bật" || fail "FCM chưa bật"

section "8. GIÁM SÁT (Prometheus, Grafana)"
prom=$(curl -s -o /dev/null -w '%{http_code}' http://127.0.0.1:9090/-/ready)
graf=$(curl -s -o /dev/null -w '%{http_code}' http://127.0.0.1:3000/api/health)
echo "Prometheus /-/ready -> $prom | Grafana /api/health -> $graf"
[ "$prom" = 200 ] && [ "$graf" = 200 ] && pass "Prometheus và Grafana hoạt động" || fail "Prometheus $prom, Grafana $graf"

if [ "$LIVE" = 1 ]; then
    section "9. DIỄN TẬP AUTOHEAL (container tạm luôn báo unhealthy)"
    drill=evidence-autoheal-drill
    docker rm -f "$drill" >/dev/null 2>&1
    docker run -d --name "$drill" --label bizconnect.autoheal=true \
        --health-cmd 'exit 1' --health-interval 3s --health-retries 1 --health-start-period 1s \
        alpine:latest sleep 600 >/dev/null
    echo "Đã tạo container giả lập bị treo; chờ autoheal xử lý (tối đa 90 giây)..."
    ah=$($P ps -q autoheal)
    for _ in $(seq 1 18); do docker logs --since 2m "$ah" 2>&1 | grep -q "$drill" && break; sleep 5; done
    docker logs --since 2m "$ah" 2>&1 | grep "$drill" | tail -2
    restarted=$(docker logs --since 2m "$ah" 2>&1 | grep -c "$drill")
    docker rm -f "$drill" >/dev/null 2>&1; echo "Đã xóa container giả lập."
    [ "$restarted" -gt 0 ] && pass "autoheal tự khởi động lại container treo ($restarted lần)" || fail "autoheal không xử lý container treo trong 90 giây"

    section "10. DIỄN TẬP SAO LƯU + KHÔI PHỤC (database tạm, không đụng database thật)"
    $P exec -T database-backup python3 /opt/backup/backup.py dump-all --config /run/bizconnect-backup/config.json
    latest=$($P exec -T database-backup sh -c 'ls -t /backups/iam_db/*.dump | head -1')
    echo "Khôi phục thử: $latest -> bizconnect_restore_evidence"
    # template0: createdb refuses template1 once the image's collation library is newer than the one it was created with.
    $P exec -T postgres bash /run/demo-config/run sh -c 'dropdb -U "$POSTGRES_USER" --if-exists bizconnect_restore_evidence; createdb -U "$POSTGRES_USER" -T template0 bizconnect_restore_evidence'
    $P exec -T database-backup python3 /opt/backup/backup.py restore --config /run/bizconnect-backup/config.json \
        --archive "$latest" --target-database bizconnect_restore_evidence --confirm-target bizconnect_restore_evidence --apply
    tables=$($P exec -T postgres bash /run/demo-config/run sh -c 'psql -U "$POSTGRES_USER" -d bizconnect_restore_evidence -Atc "select count(*) from pg_stat_user_tables"' | tr -d '[:space:]')
    echo "Số bảng khôi phục được: $tables"
    $P exec -T postgres bash /run/demo-config/run sh -c 'dropdb -U "$POSTGRES_USER" bizconnect_restore_evidence' && echo "Đã xóa database tạm."
    [ "${tables:-0}" -gt 0 ] 2>/dev/null && pass "sao lưu và khôi phục thử thành công ($tables bảng)" || fail "khôi phục thử thất bại"

    section "11. KIỂM THỬ TẢI NHỎ (k6, chế độ verify)"
    if bash tests/loadtests/run-all.sh 2>&1 | tail -8; then pass "k6: các bài kiểm thử đạt"; else fail "k6: có bài không đạt"; fi
fi

section "TỔNG KẾT"
for r in "${RESULT[@]}"; do echo "$r"; done
[ "$LIVE" = 1 ] || echo "(Chạy 'bash deploy/evidence.sh --live' để thêm diễn tập autoheal, khôi phục sao lưu và k6.)"
echo
echo "Đã lưu bằng chứng vào: $PWD/$OUT"
